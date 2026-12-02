using System.Net;

using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.Sessions;

[Trait("Category", "Integration")]
public sealed class EndOtherSessionsTests : IAsyncLifetime
{
    private const string Path = "/api/account/sessions/end-others";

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
    public async Task EveryOtherSessionOfTheAccountEndsAndTheCurrentOneAndOtherAccountsKeepWorking()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services, "end-others@example.test").ConfigureAwait(true);
        Guid strangerId = await PlatformScope.CreateAccountAsync(api.Services, "end-others-stranger@example.test").ConfigureAwait(true);
        StartedDeviceSession current = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        StartedDeviceSession second = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        StartedDeviceSession third = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        StartedDeviceSession stranger = await SessionSeed.StartAsync(fixture, strangerId).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, current).ConfigureAwait(true);
        using ApiSession endedDevice = await SessionSeed.SignedInAsync(api, second).ConfigureAwait(true);
        using ApiSession strangerDevice = await SessionSeed.SignedInAsync(api, stranger).ConfigureAwait(true);

        using HttpResponseMessage response = await session.PostAsync(Path, body: null).ConfigureAwait(true);
        using HttpResponseMessage currentProbe = await session.PostAsync(ProbePath, body: null).ConfigureAwait(true);
        using HttpResponseMessage endedProbe = await endedDevice.PostAsync(ProbePath, body: null).ConfigureAwait(true);
        using HttpResponseMessage strangerProbe = await strangerDevice.PostAsync(ProbePath, body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, currentProbe.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, endedProbe.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, strangerProbe.StatusCode);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Guid[] remaining = await platform.DeviceSessions.OrderBy(stored => stored.Id).Select(stored => stored.Id).ToArrayAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            AuditEntry audit = await platform.AuditEntries.AsNoTracking().SingleAsync(entry => entry.Action == AuditActions.OtherSessionsEnded, TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(new[] { current.SessionId, stranger.SessionId }.Order().ToArray(), remaining);
            Assert.DoesNotContain(third.SessionId, remaining);
            Assert.Equal(accountId, audit.ActorAccountId);
            Assert.False(string.IsNullOrEmpty(audit.ClientAddressHash));
        }
    }

    [Fact]
    public async Task ASingleSessionStillSucceedsAndKeepsTheCurrentOne()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services, "end-others-alone@example.test").ConfigureAwait(true);
        StartedDeviceSession current = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, current).ConfigureAwait(true);

        using HttpResponseMessage response = await session.PostAsync(Path, body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(1, await platform.DeviceSessions.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task AMissingAntiforgeryTokenIsRejectedAndNothingEnds()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services, "end-others-csrf@example.test").ConfigureAwait(true);
        StartedDeviceSession current = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        _ = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, current).ConfigureAwait(true);

        using HttpResponseMessage response = await session.PostAsync(Path, body: null, withAntiforgery: false).ConfigureAwait(true);

        using System.Text.Json.JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(2, await platform.DeviceSessions.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }
}