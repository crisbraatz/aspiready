using System.Diagnostics;
using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Invitations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Invitations.Acceptance.ExchangeInvitationToken;

[Trait("Category", "Integration")]
public sealed class ExchangeInvitationTokenTests : IAsyncLifetime
{
    private const string InvitationCookie = "__Host-aspiready-invitation";

    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ValidTokenReturnsTheSummaryAndSetsTheHardenedInvitationCookie()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);

        using HttpResponseMessage response = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(InvitationSeed.DefaultEmail, body.RootElement.GetProperty("email").GetString());
        Assert.Equal(seeded.Invitation.ExpiresAt, body.RootElement.GetProperty("expiresAt").GetDateTimeOffset());
        Assert.False(body.RootElement.TryGetProperty("token", out JsonElement _));
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());

        string cookie = session.LastSetCookies.Single(value => value.StartsWith(InvitationCookie + "=", StringComparison.Ordinal));
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("max-age=1800", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("domain=", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(seeded.Token, cookie, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExpiredInvitationAnswers410WithTheExpiredCode()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);

        fixture.Time.Advance(TimeSpan.FromHours(25));
        using HttpResponseMessage response = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Gone, "invitation.expired").ConfigureAwait(true);
        Assert.Null(session.CookieValue(InvitationCookie));
    }

    [Fact]
    public async Task EveryInvalidReasonGivesTheSameStatusAndBody()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        await session.RefreshAntiforgeryAsync().ConfigureAwait(true);

        List<string> bodies = [];
        string[] tokens = [Convert.ToBase64String(new byte[32]), "short", "   ", string.Empty, new string('x', 5000), seeded.Token + "tampered"];

        foreach (string token in tokens)
        {
            bodies.Add(await ExchangeBodyAsync(session, token).ConfigureAwait(true));
        }

        await InvitationFlow.MarkAsync(fixture, seeded.Invitation.Id, InvitationState.Accepted).ConfigureAwait(true);
        bodies.Add(await ExchangeBodyAsync(session, seeded.Token).ConfigureAwait(true));

        await InvitationFlow.MarkAsync(fixture, seeded.Invitation.Id, InvitationState.Revoked).ConfigureAwait(true);
        bodies.Add(await ExchangeBodyAsync(session, seeded.Token).ConfigureAwait(true));

        await InvitationFlow.MarkAsync(fixture, seeded.Invitation.Id, InvitationState.Pending).ConfigureAwait(true);
        await BootstrapTestSupport.AddPlatformAdministratorAsync(fixture, TestContext.Current.CancellationToken).ConfigureAwait(true);
        bodies.Add(await ExchangeBodyAsync(session, seeded.Token).ConfigureAwait(true));

        Assert.All(bodies, body => Assert.Equal(bodies[0], body));
        Assert.Contains("invitation.invalid", bodies[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task InvalidAnswersAreNoStoreAndNeverSetTheInvitationCookie()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        _ = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);

        using HttpResponseMessage response = await InvitationFlow.ExchangeAsync(session, "unknown-token").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Null(session.CookieValue(InvitationCookie));
    }

    [Fact]
    public async Task ThePolicyAllowsTenAttemptsAndThenAnswers429()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        _ = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api, clientAddress: "203.0.113.50");
        await session.RefreshAntiforgeryAsync().ConfigureAwait(true);

        for (int attempt = 0; attempt < 10; attempt++)
        {
            using HttpResponseMessage allowed = await session.PostAsync("/api/invitations/exchange", new { token = "guess-" + attempt }).ConfigureAwait(true);
            Assert.Equal(HttpStatusCode.BadRequest, allowed.StatusCode);
        }

        using HttpResponseMessage limited = await session.PostAsync("/api/invitations/exchange", new { token = "guess-last" }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(limited, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
        Assert.True(limited.Headers.Contains("Retry-After"));
        Assert.Equal("no-store", limited.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task TokenAndEmailNeverAppearInLogsOrTraceTags()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        List<string> tagValues = [];
        using ActivityListener listener = new()
        {
            ShouldListenTo = _ => true,
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                lock (tagValues)
                {
                    tagValues.AddRange(activity.TagObjects.Select(tag => tag.Value?.ToString() ?? string.Empty));
                    tagValues.Add(activity.DisplayName);
                }
            },
        };
        ActivitySource.AddActivityListener(listener);

        using HttpResponseMessage response = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);
        using HttpResponseMessage current = await session.GetAsync("/api/invitations/current").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
        Assert.NotEmpty(tagValues);
        Assert.DoesNotContain(tagValues, value => value.Contains(seeded.Token, StringComparison.Ordinal) || value.Contains(InvitationSeed.DefaultEmail, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(seeded.Token, StringComparison.Ordinal) || message.Contains(InvitationSeed.DefaultEmail, StringComparison.OrdinalIgnoreCase));
    }

    private static async Task<string> ExchangeBodyAsync(ApiSession session, string token)
    {
        using HttpResponseMessage response = await session.PostAsync("/api/invitations/exchange", new { token }).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        return await ProblemAssert.BodyWithoutTraceAsync(response).ConfigureAwait(false);
    }
}