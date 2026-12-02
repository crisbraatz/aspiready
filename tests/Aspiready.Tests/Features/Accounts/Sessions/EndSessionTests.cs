using System.Net;

using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.Sessions;

[Trait("Category", "Integration")]
public sealed class EndSessionTests : IAsyncLifetime
{
    private const string ProbePath = "/api/account/recovery-key/acknowledgment";

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
        _ = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task EndingAnotherSessionDeletesItAuditsItAndItsNextRequestGets401()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId) = await PrepareAsync().ConfigureAwait(true);
        StartedDeviceSession current = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        StartedDeviceSession other = await SessionSeed.StartAsync(fixture, accountId, SessionSeed.FirefoxOnLinux).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, current).ConfigureAwait(true);
        using ApiSession otherDevice = await SessionSeed.SignedInAsync(api, other).ConfigureAwait(true);
        using HttpResponseMessage before = await otherDevice.PostAsync(ProbePath, body: null).ConfigureAwait(true);

        using HttpResponseMessage response = await DeleteAsync(session, other.SessionId).ConfigureAwait(true);
        using HttpResponseMessage after = await otherDevice.PostAsync(ProbePath, body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, before.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        _ = await ProblemAssert.HoldsAsync(after, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal([current.SessionId], await platform.DeviceSessions.Select(stored => stored.Id).ToArrayAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            AuditEntry audit = await platform.AuditEntries.AsNoTracking().SingleAsync(entry => entry.Action == AuditActions.SessionEnded, TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(accountId, audit.ActorAccountId);
            Assert.Equal(other.SessionId, audit.SubjectId);
            Assert.False(string.IsNullOrEmpty(audit.ClientAddressHash));
            Assert.DoesNotContain("198.51.100.23", audit.ClientAddressHash, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task ASessionOfAnotherAccountAndAnUnknownIdAnswerTheSame404AndChangeNothing()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId) = await PrepareAsync().ConfigureAwait(true);
        Guid strangerId = await PlatformScope.CreateAccountAsync(api.Services, "stranger-sessions@example.test").ConfigureAwait(true);
        StartedDeviceSession current = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        StartedDeviceSession foreign = await SessionSeed.StartAsync(fixture, strangerId).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, current).ConfigureAwait(true);

        using HttpResponseMessage ofAnotherAccount = await DeleteAsync(session, foreign.SessionId).ConfigureAwait(true);
        using HttpResponseMessage unknown = await DeleteAsync(session, Guid.NewGuid()).ConfigureAwait(true);

        using System.Text.Json.JsonDocument first = await ProblemAssert.HoldsAsync(ofAnotherAccount, HttpStatusCode.NotFound, "session.notFound").ConfigureAwait(true);
        using System.Text.Json.JsonDocument second = await ProblemAssert.HoldsAsync(unknown, HttpStatusCode.NotFound, "session.notFound").ConfigureAwait(true);
        Assert.Equal(await ProblemAssert.BodyWithoutTraceAsync(ofAnotherAccount).ConfigureAwait(true), await ProblemAssert.BodyWithoutTraceAsync(unknown).ConfigureAwait(true), StringComparer.Ordinal);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(2, await platform.DeviceSessions.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.Equal(0, await platform.AuditEntries.CountAsync(entry => entry.Action == AuditActions.SessionEnded, TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task EndingTheCurrentSessionWorksAndItsNextRequestGets401()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId) = await PrepareAsync().ConfigureAwait(true);
        StartedDeviceSession current = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, current).ConfigureAwait(true);

        using HttpResponseMessage response = await DeleteAsync(session, current.SessionId).ConfigureAwait(true);
        using HttpResponseMessage after = await session.PostAsync(ProbePath, body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        _ = await ProblemAssert.HoldsAsync(after, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    [Fact]
    public async Task AMissingAntiforgeryTokenIsRejectedAndTheSessionSurvives()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId) = await PrepareAsync().ConfigureAwait(true);
        StartedDeviceSession current = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        StartedDeviceSession other = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, current).ConfigureAwait(true);

        using HttpResponseMessage response = await DeleteAsync(session, other.SessionId, withAntiforgery: false).ConfigureAwait(true);

        using System.Text.Json.JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(2, await platform.DeviceSessions.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task AnAnonymousRequestGets401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);
        await anonymous.RefreshAntiforgeryAsync().ConfigureAwait(true);

        using HttpResponseMessage response = await DeleteAsync(anonymous, Guid.NewGuid()).ConfigureAwait(true);

        using System.Text.Json.JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    private static async Task<HttpResponseMessage> DeleteAsync(ApiSession session, Guid sessionId, bool withAntiforgery = true)
    {
        using HttpRequestMessage request = new(HttpMethod.Delete, new Uri($"/api/account/sessions/{sessionId}", UriKind.Relative));
        string? token = session.CookieValue(ApiSession.AntiforgeryCookie);

        if (withAntiforgery && token is not null)
        {
            request.Headers.Add(ApiSession.AntiforgeryHeader, token);
        }

        return await session.SendAsync(request).ConfigureAwait(false);
    }

    private static async Task<(IntegrationFixture Fixture, ApiFactory Api, Guid AccountId)> PrepareAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services, "end-session@example.test").ConfigureAwait(false);

        return (fixture, api, accountId);
    }
}