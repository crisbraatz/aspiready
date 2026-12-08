using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Invitations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Invitations.Acceptance.GetCurrentInvitation;

[Trait("Category", "Integration")]
public sealed class GetCurrentInvitationTests : IAsyncLifetime
{
    private const string InvitationCookie = "__Host-aspiready-invitation";

    private const string CurrentPath = "/api/invitations/current";

    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task WithoutTheCookieTheAnswerIsTheGenericInvalidProblem()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(true);
        using ApiSession session = new(api);

        using HttpResponseMessage response = await session.GetAsync(CurrentPath).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "invitation.invalid").ConfigureAwait(true);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task AfterTheExchangeTheSummaryIsReturnedWithoutTheToken()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);

        using HttpResponseMessage response = await session.GetAsync(CurrentPath).ConfigureAwait(true);
        string raw = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(raw);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(InvitationSeed.DefaultEmail, body.RootElement.GetProperty("email").GetString());
        Assert.DoesNotContain(seeded.Token, raw, StringComparison.Ordinal);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task ATamperedCookieIsInvalid()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession exchanged = new(api);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(exchanged, seeded.Token).ConfigureAwait(true);
        string value = exchanged.CookieValue(InvitationCookie)!;
        using ApiSession tampered = new(api);
        tampered.AddCookie(InvitationCookie, value[..^4] + "AAAA");

        using HttpResponseMessage response = await tampered.GetAsync(CurrentPath).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "invitation.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task TheCookieStopsWorkingAfterItsThirtyMinutes()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);

        fixture.Time.Advance(TimeSpan.FromMinutes(31));
        using HttpResponseMessage response = await session.GetAsync(CurrentPath).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "invitation.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task TheInvitationExpiringAfterTheExchangeAnswers410()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture, validity: TimeSpan.FromMinutes(10)).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);

        fixture.Time.Advance(TimeSpan.FromMinutes(11));
        using HttpResponseMessage response = await session.GetAsync(CurrentPath).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Gone, "invitation.expired").ConfigureAwait(true);
    }

    [Fact]
    public async Task ARevokedOrAcceptedInvitationInvalidatesTheCookie()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);

        await InvitationFlow.MarkAsync(fixture, seeded.Invitation.Id, InvitationState.Revoked).ConfigureAwait(true);
        using HttpResponseMessage response = await session.GetAsync(CurrentPath).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "invitation.invalid").ConfigureAwait(true);
    }
}