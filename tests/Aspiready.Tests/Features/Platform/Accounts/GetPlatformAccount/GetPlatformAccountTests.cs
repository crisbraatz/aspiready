using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Platform.Accounts.GetPlatformAccount;

[Trait("Category", "Integration")]
public sealed class GetPlatformAccountTests : IAsyncLifetime
{
    private const string Path = "/api/platform/accounts";

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ReturnsEveryFactOfTheAccountWithItsVersion()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        DateTimeOffset created = new(2026, 11, 3, 8, 0, 0, TimeSpan.Zero);
        DateTimeOffset lastAccess = new(2026, 12, 8, 9, 12, 0, TimeSpan.Zero);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "detail-admin@example.test").ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "ana@example.test", "Ana Beatriz", createdAt: created, lastAccessAt: lastAccess, platformAdministrator: true).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.GetAsync($"{Path}/{target}").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        using JsonDocument body = await ReadAsync(response).ConfigureAwait(true);
        JsonElement detail = body.RootElement;

        Assert.Equal(target, detail.GetProperty("accountId").GetGuid());
        Assert.Equal("Ana Beatriz", detail.GetProperty("name").GetString());
        Assert.Equal("ana@example.test", detail.GetProperty("email").GetString());
        Assert.Equal("active", detail.GetProperty("status").GetString());
        Assert.Equal(created, detail.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(lastAccess, detail.GetProperty("lastAccessAt").GetDateTimeOffset());
        Assert.True(detail.GetProperty("isPlatformAdministrator").GetBoolean());
        Assert.Equal(0, detail.GetProperty("activeSessionCount").GetInt32());
        Assert.False(detail.GetProperty("isSelf").GetBoolean());
        Assert.Equal(1, detail.GetProperty("version").GetInt32());
    }

    [Fact]
    public async Task TheOwnAccountIsMarkedSelfAndABlockedAccountIsReportedBlocked()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "self-admin@example.test").ConfigureAwait(true);
        Guid blocked = await PlatformAccountSeed.AddAsync(fixture, api, "blocked@example.test", "Blocked Person", AccountStatus.Blocked).ConfigureAwait(true);

        using HttpResponseMessage own = await administrator.Session.GetAsync($"{Path}/{administrator.AccountId}").ConfigureAwait(true);
        using HttpResponseMessage other = await administrator.Session.GetAsync($"{Path}/{blocked}").ConfigureAwait(true);

        using JsonDocument ownBody = await ReadAsync(own).ConfigureAwait(true);
        using JsonDocument otherBody = await ReadAsync(other).ConfigureAwait(true);
        Assert.True(ownBody.RootElement.GetProperty("isSelf").GetBoolean());
        Assert.True(ownBody.RootElement.GetProperty("isPlatformAdministrator").GetBoolean());
        Assert.Equal("blocked", otherBody.RootElement.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, otherBody.RootElement.GetProperty("lastAccessAt").ValueKind);
    }

    [Fact]
    public async Task OnlySessionsInsideTheIdleAndAbsoluteLimitsAreCounted()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        SessionOptions limits = new();
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "sessions-admin@example.test").ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "sessions@example.test", "Sessions Person").ConfigureAwait(true);
        _ = await SessionSeed.StartAsync(fixture, target).ConfigureAwait(true);
        StartedDeviceSession idle = await SessionSeed.StartAsync(fixture, target).ConfigureAwait(true);
        StartedDeviceSession old = await SessionSeed.StartAsync(fixture, target).ConfigureAwait(true);
        DateTimeOffset now = fixture.Time.GetUtcNow();
        await SessionSeed.SetLastUsedAsync(fixture, idle.SessionId, now - limits.IdleTimeout - TimeSpan.FromMinutes(1)).ConfigureAwait(true);
        await SessionSeed.SetCreatedAsync(fixture, old.SessionId, now - limits.AbsoluteLifetime - TimeSpan.FromMinutes(1)).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.GetAsync($"{Path}/{target}").ConfigureAwait(true);

        using JsonDocument body = await ReadAsync(response).ConfigureAwait(true);
        Assert.Equal(1, body.RootElement.GetProperty("activeSessionCount").GetInt32());
    }

    [Fact]
    public async Task AnUnknownAccountIsNotFoundAndANonAdministratorIsForbidden()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "missing-admin@example.test").ConfigureAwait(true);
        using SeededAccount member = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "missing-member@example.test", platformAdministrator: false).ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage unknown = await administrator.Session.GetAsync($"{Path}/{Guid.CreateVersion7()}").ConfigureAwait(true);
        using HttpResponseMessage forbidden = await member.Session.GetAsync($"{Path}/{administrator.AccountId}").ConfigureAwait(true);
        using HttpResponseMessage unauthenticated = await anonymous.GetAsync($"{Path}/{administrator.AccountId}").ConfigureAwait(true);

        using JsonDocument notFoundProblem = await ProblemAssert.HoldsAsync(unknown, HttpStatusCode.NotFound, "account.notFound").ConfigureAwait(true);
        using JsonDocument forbiddenProblem = await ProblemAssert.HoldsAsync(forbidden, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        using JsonDocument unauthenticatedProblem = await ProblemAssert.HoldsAsync(unauthenticated, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    private static async Task<JsonDocument> ReadAsync(HttpResponseMessage response)
    {
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false));
    }

    [Fact]
    public async Task TheDetailCarriesThePhotoVersionOrNull()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "photo-detail-admin@example.test").ConfigureAwait(true);
        Guid withPhoto = await PlatformAccountSeed.AddAsync(fixture, api, "photo-with@example.test", "With Photo").ConfigureAwait(true);
        Guid photo = await AccountPhotoSeed.SetAsync(fixture, withPhoto).ConfigureAwait(true);

        using HttpResponseMessage first = await administrator.Session.GetAsync($"{Path}/{withPhoto}").ConfigureAwait(true);
        using HttpResponseMessage second = await administrator.Session.GetAsync($"{Path}/{administrator.AccountId}").ConfigureAwait(true);
        using JsonDocument firstBody = await ReadAsync(first).ConfigureAwait(true);
        using JsonDocument secondBody = await ReadAsync(second).ConfigureAwait(true);

        Assert.Equal(photo, firstBody.RootElement.GetProperty("photoVersion").GetGuid());
        Assert.Equal(JsonValueKind.Null, secondBody.RootElement.GetProperty("photoVersion").ValueKind);
    }

    [Fact]
    public async Task ATombstoneAnswersNotFoundLikeAnUnknownAccountForTheDetailAndItsOrganizations()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "tombstone-detail-admin@example.test").ConfigureAwait(true);
        Guid tombstone = await EmailChangeFlow.AddTombstoneAsync(fixture).ConfigureAwait(true);
        SeededOrganization organization = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        await OrganizationMembershipSeed.AddAsync(fixture, tombstone, organization.Organization.Id, MembershipRole.Member, MembershipStatus.Removed).ConfigureAwait(true);

        using HttpResponseMessage detail = await administrator.Session.GetAsync($"{Path}/{tombstone}").ConfigureAwait(true);
        using HttpResponseMessage organizations = await administrator.Session.GetAsync($"{Path}/{tombstone}/organizations").ConfigureAwait(true);

        using JsonDocument detailProblem = await ProblemAssert.HoldsAsync(detail, HttpStatusCode.NotFound, "account.notFound").ConfigureAwait(true);
        using JsonDocument organizationsProblem = await ProblemAssert.HoldsAsync(organizations, HttpStatusCode.NotFound, "account.notFound").ConfigureAwait(true);
    }
}