using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Platform.Organizations.GetPlatformOrganization;

[Trait("Category", "Integration")]
public sealed class GetPlatformOrganizationTests : IAsyncLifetime
{
    private const string Path = "/api/platform/organizations";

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
    public async Task ReturnsEveryFactOfAnOrganizationWithItsVersionToANonMemberAdministrator()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Configuring Co", "responsible@example.test", provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "detail-admin@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.GetAsync($"{Path}/{seeded.Organization.Id}").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        JsonElement detail = body.RootElement;

        Assert.Equal(seeded.Organization.Id, detail.GetProperty("organizationId").GetGuid());
        Assert.Equal("Configuring Co", detail.GetProperty("name").GetString());
        Assert.Equal("needsConfiguration", detail.GetProperty("status").GetString());
        Assert.Equal("responsible@example.test", detail.GetProperty("responsibleEmail").GetString());
        Assert.True(detail.GetProperty("invitationManageable").GetBoolean());
        Assert.Equal($"org_{seeded.Organization.Id:N}", detail.GetProperty("databaseName").GetString());
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("logoVersion").ValueKind);
        Assert.Equal(seeded.Organization.CreatedAt, detail.GetProperty("createdAt").GetDateTimeOffset());
        Assert.True(detail.GetProperty("version").GetUInt32() > 0);
    }

    [Fact]
    public async Task ASuspendedOrganizationIsStillReadableAndItsAcceptedResponsibleIsHidden()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Suspended Co", "responsible@example.test", state: InvitationState.Accepted, provisioned: true, status: OrganizationStatus.Suspended).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "detail-admin@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.GetAsync($"{Path}/{seeded.Organization.Id}").ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("suspended", body.RootElement.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("responsibleEmail").ValueKind);
        Assert.False(body.RootElement.GetProperty("invitationManageable").GetBoolean());
    }

    [Fact]
    public async Task AnUnknownOrganizationIsNotFound()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "detail-admin@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.GetAsync($"{Path}/{Guid.CreateVersion7()}").ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
    }

    [Fact]
    public async Task ANonAdministratorIsForbiddenEvenAsAMember()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);

        using HttpResponseMessage response = await scenario.Administrator.Session.GetAsync($"{Path}/{scenario.OrganizationId}").ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
    }

    [Fact]
    public async Task AnonymousCallersAreUnauthenticated()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage response = await anonymous.GetAsync($"{Path}/{Guid.CreateVersion7()}").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}