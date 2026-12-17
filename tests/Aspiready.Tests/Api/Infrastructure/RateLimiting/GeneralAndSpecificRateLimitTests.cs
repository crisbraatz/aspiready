using System.Net;
using System.Text.Json;

using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Api.Infrastructure.RateLimiting;

[Trait("Category", "Integration")]
public sealed class GeneralAndSpecificRateLimitTests : IAsyncLifetime
{
    private const string ExchangePath = "/api/invitations/exchange";

    private const string CountedPath = "/api/antiforgery/token";

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        await fixture.DiscardWorkerAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task TheSpecificPolicyAnswersWhenItTripsFirst()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Dictionary<string, string?> settings = new(StringComparer.Ordinal)
        {
            ["RateLimiting:TokenExchange:PermitLimit"] = "1",
            ["RateLimiting:General:AnonymousPerClientAddress"] = "3",
            ["RateLimiting:General:ClientAddressCeiling"] = "100",
        };
        ApiFactory api = fixture.CreateApi(settings);
        await using (api.ConfigureAwait(true))
        {
            await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(true);

            using ApiSession session = new(api, clientAddress: "203.0.113.50");

            using HttpResponseMessage first = await session.PostAsync(ExchangePath, new { token = "unknown" }, withAntiforgery: false).ConfigureAwait(true);
            using HttpResponseMessage specific = await session.PostAsync(ExchangePath, new { token = "unknown" }, withAntiforgery: false).ConfigureAwait(true);
            using HttpResponseMessage third = await session.GetAsync(CountedPath).ConfigureAwait(true);
            using HttpResponseMessage general = await session.GetAsync(CountedPath).ConfigureAwait(true);

            Assert.NotEqual(HttpStatusCode.TooManyRequests, first.StatusCode);
            using JsonDocument specificProblem = await ProblemAssert.HoldsAsync(specific, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.Equal(HttpStatusCode.NoContent, third.StatusCode);
            using JsonDocument generalProblem = await ProblemAssert.HoldsAsync(general, HttpStatusCode.TooManyRequests, "rateLimit.general").ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task TheGeneralLayerAnswersWhenItTripsFirst()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Dictionary<string, string?> settings = new(StringComparer.Ordinal)
        {
            ["RateLimiting:TokenExchange:PermitLimit"] = "100",
            ["RateLimiting:General:AnonymousPerClientAddress"] = "1",
            ["RateLimiting:General:ClientAddressCeiling"] = "100",
        };
        ApiFactory api = fixture.CreateApi(settings);
        await using (api.ConfigureAwait(true))
        {
            await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(true);

            using ApiSession session = new(api, clientAddress: "203.0.113.60");

            using HttpResponseMessage first = await session.PostAsync(ExchangePath, new { token = "unknown" }, withAntiforgery: false).ConfigureAwait(true);
            using HttpResponseMessage general = await session.PostAsync(ExchangePath, new { token = "unknown" }, withAntiforgery: false).ConfigureAwait(true);

            Assert.NotEqual(HttpStatusCode.TooManyRequests, first.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(general, HttpStatusCode.TooManyRequests, "rateLimit.general").ConfigureAwait(true);
        }
    }
}