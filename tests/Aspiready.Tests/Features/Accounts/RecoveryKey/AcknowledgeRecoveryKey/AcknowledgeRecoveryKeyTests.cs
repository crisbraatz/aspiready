using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.RecoveryKey.AcknowledgeRecoveryKey;

[Trait("Category", "Integration")]
public sealed class AcknowledgeRecoveryKeyTests : IAsyncLifetime
{
    private const string AcknowledgmentPath = "/api/account/recovery-key/acknowledgment";

    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task AuthenticatedAccountRecordsTheAcknowledgmentOnceWithAnAuditEntry()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api, clientAddress: "203.0.113.90");
        _ = await InvitationFlow.CompleteAsync(fixture, session, seeded).ConfigureAwait(true);
        DateTimeOffset acknowledgedAt = fixture.Time.GetUtcNow();

        using HttpResponseMessage response = await session.PostAsync(AcknowledgmentPath, body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Account account = await platform.Users.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            AuditEntry audit = await platform.AuditEntries.SingleAsync(entry => entry.Action == AuditActions.RecoveryKeyAcknowledged, TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(acknowledgedAt, account.RecoveryKeyAcknowledgedAt);
            Assert.Equal(account.Id, audit.ActorAccountId);
            Assert.Equal(account.Id, audit.SubjectId);
            Assert.Equal(acknowledgedAt, audit.OccurredAt);
            Assert.Equal(44, audit.ClientAddressHash!.Length);
        }
    }

    [Fact]
    public async Task RepeatingTheAcknowledgmentIsIdempotent()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        _ = await InvitationFlow.CompleteAsync(fixture, session, seeded).ConfigureAwait(true);
        using HttpResponseMessage first = await session.PostAsync(AcknowledgmentPath, body: null).ConfigureAwait(true);
        DateTimeOffset firstTime = fixture.Time.GetUtcNow();

        fixture.Time.Advance(TimeSpan.FromMinutes(5));
        using HttpResponseMessage second = await session.PostAsync(AcknowledgmentPath, body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(firstTime, (await platform.Users.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)).RecoveryKeyAcknowledgedAt);
            Assert.Equal(1, await platform.AuditEntries.CountAsync(entry => entry.Action == AuditActions.RecoveryKeyAcknowledged, TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task AnonymousRequestsAreRejectedWith401AndTheAuthenticationCode()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        await session.RefreshAntiforgeryAsync().ConfigureAwait(true);

        using HttpResponseMessage response = await session.PostAsync(AcknowledgmentPath, body: null).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task AuthenticatedRequestWithoutTheAntiforgeryHeaderIsRejected()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        _ = await InvitationFlow.CompleteAsync(fixture, session, seeded).ConfigureAwait(true);

        using HttpResponseMessage response = await session.PostAsync(AcknowledgmentPath, body: null, withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Null((await platform.Users.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)).RecoveryKeyAcknowledgedAt);
        }
    }

    [Fact]
    public async Task TheTokenIssuedBeforeSigningInIsNotAcceptedAfterwards()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);
        string anonymousToken = session.CookieValue(ApiSession.AntiforgeryCookie)!;
        string options = await InvitationFlow.CreateOptionsAsync(session, "Ana").ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();
        using HttpResponseMessage accepted = await InvitationFlow.AcceptAsync(session, "Ana", authenticator.Create(options)).ConfigureAwait(true);
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri(AcknowledgmentPath, UriKind.Relative));
        request.Headers.Add(ApiSession.AntiforgeryHeader, anonymousToken);

        using HttpResponseMessage response = await session.SendAsync(request).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
        Assert.NotEqual(anonymousToken, session.CookieValue(ApiSession.AntiforgeryCookie), StringComparer.Ordinal);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
    }
}