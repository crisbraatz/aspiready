using System.Globalization;
using System.Net;
using System.Text.Json;

using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Api.Infrastructure.RateLimiting;

[Trait("Category", "Integration")]
public sealed class ValkeyRateLimitTests : IAsyncLifetime
{
    private const string LimitedPath = "/api/invitations/current";

    private const string ExchangePath = "/api/invitations/exchange";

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
    public async Task RequestsBeyondThePermitLimitGet429WithRetryAfterAndTheStableCode()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = LimitedApi(fixture, permitLimit: 3, window: "00:00:30");
        await using (api.ConfigureAwait(true))
        {
            using ApiSession session = new(api, clientAddress: "203.0.113.10");

            for (int attempt = 0; attempt < 3; attempt++)
            {
                using HttpResponseMessage allowed = await session.GetAsync(LimitedPath).ConfigureAwait(true);
                Assert.Equal(HttpStatusCode.BadRequest, allowed.StatusCode);
            }

            using HttpResponseMessage limited = await session.GetAsync(LimitedPath).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(limited, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            int retryAfter = int.Parse(limited.Headers.GetValues("Retry-After").Single(), CultureInfo.InvariantCulture);
            Assert.InRange(retryAfter, 1, 30);
        }
    }

    [Fact]
    public async Task TokenExchangeHasItsOwnCounterSeparateFromTheOtherInvitationEndpoints()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["RateLimiting:TokenExchange:PermitLimit"] = "2",
            ["RateLimiting:TokenExchange:Window"] = "00:00:30",
            ["RateLimiting:Invitations:PermitLimit"] = "4",
            ["RateLimiting:Invitations:Window"] = "00:00:30",
        });
        await using (api.ConfigureAwait(true))
        {
            using ApiSession session = new(api, clientAddress: "203.0.113.16");
            await session.RefreshAntiforgeryAsync().ConfigureAwait(true);

            using HttpResponseMessage firstExchange = await session.PostAsync(ExchangePath, new { token = "anything" }).ConfigureAwait(true);
            using HttpResponseMessage secondExchange = await session.PostAsync(ExchangePath, new { token = "anything" }).ConfigureAwait(true);
            using HttpResponseMessage thirdExchange = await session.PostAsync(ExchangePath, new { token = "anything" }).ConfigureAwait(true);
            HttpStatusCode[] currents = new HttpStatusCode[5];

            for (int attempt = 0; attempt < currents.Length; attempt++)
            {
                using HttpResponseMessage current = await session.GetAsync(LimitedPath).ConfigureAwait(true);
                currents[attempt] = current.StatusCode;
            }

            Assert.Equal(HttpStatusCode.BadRequest, firstExchange.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, secondExchange.StatusCode);
            Assert.Equal(HttpStatusCode.TooManyRequests, thirdExchange.StatusCode);
            Assert.Equal(4, currents.Count(status => status == HttpStatusCode.BadRequest));
            Assert.Equal(HttpStatusCode.TooManyRequests, currents[4]);
        }
    }

    [Fact]
    public async Task EachClientAddressHasItsOwnCounter()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = LimitedApi(fixture, permitLimit: 1, window: "00:00:30");
        await using (api.ConfigureAwait(true))
        {
            using ApiSession first = new(api, clientAddress: "203.0.113.11");
            using ApiSession second = new(api, clientAddress: "203.0.113.12");

            using HttpResponseMessage firstAllowed = await first.GetAsync(LimitedPath).ConfigureAwait(true);
            using HttpResponseMessage firstLimited = await first.GetAsync(LimitedPath).ConfigureAwait(true);
            using HttpResponseMessage secondAllowed = await second.GetAsync(LimitedPath).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.BadRequest, firstAllowed.StatusCode);
            Assert.Equal(HttpStatusCode.TooManyRequests, firstLimited.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, secondAllowed.StatusCode);
        }
    }

    [Fact]
    public async Task TheCounterExpiresWithTheWindow()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = LimitedApi(fixture, permitLimit: 1, window: "00:00:02");
        await using (api.ConfigureAwait(true))
        {
            using ApiSession session = new(api, clientAddress: "203.0.113.13");

            using HttpResponseMessage allowed = await session.GetAsync(LimitedPath).ConfigureAwait(true);
            using HttpResponseMessage limited = await session.GetAsync(LimitedPath).ConfigureAwait(true);
            await Task.Delay(TimeSpan.FromSeconds(2.5), TestContext.Current.CancellationToken).ConfigureAwait(true);
            using HttpResponseMessage afterWindow = await session.GetAsync(LimitedPath).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.BadRequest, allowed.StatusCode);
            Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, afterWindow.StatusCode);
        }
    }

    [Fact]
    public async Task ParallelRequestsNeverExceedThePermitLimit()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = LimitedApi(fixture, permitLimit: 5, window: "00:00:30");
        await using (api.ConfigureAwait(true))
        {
            using ApiSession session = new(api, clientAddress: "203.0.113.14");

            HttpStatusCode[] statuses = await Task.WhenAll(Enumerable.Range(0, 20).Select(async _ =>
            {
                using HttpResponseMessage response = await session.GetAsync(LimitedPath).ConfigureAwait(false);

                return response.StatusCode;
            })).ConfigureAwait(true);

            Assert.Equal(5, statuses.Count(status => status == HttpStatusCode.BadRequest));
            Assert.Equal(15, statuses.Count(status => status == HttpStatusCode.TooManyRequests));
        }
    }

    [Fact]
    public async Task UnreachableValkeyAnswers503WithTheUnavailableCodeAndNeverLetsTheRequestThrough()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["ConnectionStrings:valkey"] = "127.0.0.1:1" });
        await using (api.ConfigureAwait(true))
        {
            using ApiSession session = new(api, clientAddress: "203.0.113.15");
            await session.RefreshAntiforgeryAsync().ConfigureAwait(true);

            using HttpResponseMessage current = await session.GetAsync(LimitedPath).ConfigureAwait(true);
            using HttpResponseMessage exchange = await session.PostAsync("/api/invitations/exchange", new { token = "anything" }).ConfigureAwait(true);

            using JsonDocument currentProblem = await ProblemAssert.HoldsAsync(current, HttpStatusCode.ServiceUnavailable, "rateLimit.unavailable").ConfigureAwait(true);
            using JsonDocument exchangeProblem = await ProblemAssert.HoldsAsync(exchange, HttpStatusCode.ServiceUnavailable, "rateLimit.unavailable").ConfigureAwait(true);
            Assert.Contains(fixture.Logs.Messages, message => message.Contains("could not reach Valkey", StringComparison.Ordinal));
            Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains("203.0.113.15", StringComparison.Ordinal));
        }
    }

    private static ApiFactory LimitedApi(IntegrationFixture fixture, int permitLimit, string window)
    {
        return fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["RateLimiting:Invitations:PermitLimit"] = permitLimit.ToString(CultureInfo.InvariantCulture),
            ["RateLimiting:Invitations:Window"] = window,
        });
    }
}