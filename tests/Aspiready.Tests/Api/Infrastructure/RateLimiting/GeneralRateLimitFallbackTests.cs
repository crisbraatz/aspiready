using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.Json;

using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Aspiready.Tests.Api.Infrastructure.RateLimiting;

[Trait("Category", "Integration")]
public sealed class GeneralRateLimitFallbackTests : IAsyncLifetime
{
    private const string UnreachableValkey = "127.0.0.1:1";

    private const string CountedPath = "/api/antiforgery/token";

    private const string FallbackMessage = "in-memory per-instance counters";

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
    public async Task UnreachableValkeyKeepsTheGeneralLimitsInMemoryWithTheSameValues()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(UnreachableSettings(anonymous: 3));
        await using (api.ConfigureAwait(true))
        {
            await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(true);

            using ApiSession session = new(api, clientAddress: "203.0.113.110");
            using ApiSession neighbour = new(api, clientAddress: "203.0.113.111");

            for (int attempt = 0; attempt < 3; attempt++)
            {
                using HttpResponseMessage allowed = await session.GetAsync(CountedPath).ConfigureAwait(true);
                Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
            }

            using HttpResponseMessage rejected = await session.GetAsync(CountedPath).ConfigureAwait(true);
            using HttpResponseMessage other = await neighbour.GetAsync(CountedPath).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(rejected, HttpStatusCode.TooManyRequests, "rateLimit.general").ConfigureAwait(true);
            Assert.InRange(int.Parse(rejected.Headers.GetValues("Retry-After").Single(), CultureInfo.InvariantCulture), 1, 60);
            Assert.Equal(HttpStatusCode.NoContent, other.StatusCode);
        }
    }

    [Fact]
    public async Task UnreachableValkeyStillAnswers503ForSecurityPolicies()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(UnreachableSettings(anonymous: 100));
        await using (api.ConfigureAwait(true))
        {
            await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(true);

            using ApiSession session = new(api, clientAddress: "203.0.113.112");

            using HttpResponseMessage exchange = await session.PostAsync("/api/invitations/exchange", new { token = "unknown" }, withAntiforgery: false).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(exchange, HttpStatusCode.ServiceUnavailable, "rateLimit.unavailable").ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task TheOutageIsLoggedOnceWithoutTheClientAddress()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(UnreachableSettings(anonymous: 100));
        await using (api.ConfigureAwait(true))
        {
            await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(true);
            fixture.Logs.Clear();

            using ApiSession session = new(api, clientAddress: "203.0.113.113");

            for (int attempt = 0; attempt < 5; attempt++)
            {
                using HttpResponseMessage response = await session.GetAsync(CountedPath).ConfigureAwait(true);
                Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            }

            _ = Assert.Single(fixture.Logs.Messages, message => message.Contains(FallbackMessage, StringComparison.Ordinal));
            Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains("203.0.113.113", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task ReadinessReportsValkeyDegraded()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(UnreachableSettings(anonymous: 100));
        await using (api.ConfigureAwait(true))
        {
            using ApiSession session = new(api);

            using HttpResponseMessage response = await session.GetAsync("/health/ready").ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("Degraded", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task DisconnectedValkeyDoesNotDelayRequests()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(UnreachableSettings(anonymous: 100));
        await using (api.ConfigureAwait(true))
        {
            await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(true);

            using ApiSession session = new(api, clientAddress: "203.0.113.114");
            using HttpResponseMessage warmUp = await session.GetAsync(CountedPath).ConfigureAwait(true);

            long started = Stopwatch.GetTimestamp();

            for (int attempt = 0; attempt < 5; attempt++)
            {
                using HttpResponseMessage response = await session.GetAsync(CountedPath).ConfigureAwait(true);
                Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            }

            Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromMilliseconds(400));
        }
    }

    [Fact]
    public async Task ATimedOutValkeyIsNotAskedAgainForFiveSeconds()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        FailingValkey failingValkey = new();
        ApiFactory api = fixture.CreateApi(
            new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["RateLimiting:General:AnonymousPerClientAddress"] = "100",
                ["RateLimiting:General:ClientAddressCeiling"] = "100",
            },
            services => _ = services.Replace(ServiceDescriptor.Singleton(failingValkey.Multiplexer)));
        await using (api.ConfigureAwait(true))
        {
            await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(true);

            using ApiSession session = new(api, clientAddress: "203.0.113.117");

            for (int attempt = 0; attempt < 4; attempt++)
            {
                using HttpResponseMessage response = await session.GetAsync(CountedPath).ConfigureAwait(true);
                Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            }

            Assert.Equal(1, failingValkey.CommandCount);

            fixture.Time.Advance(TimeSpan.FromSeconds(6));
            using HttpResponseMessage afterTheDelay = await session.GetAsync(CountedPath).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.NoContent, afterTheDelay.StatusCode);
            Assert.Equal(2, failingValkey.CommandCount);
        }
    }

    [Fact]
    public async Task TheAnonymousLayerStillLimitsBeforeTheInstallationSecretExists()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["RateLimiting:General:AnonymousPerClientAddress"] = "2",
            ["RateLimiting:General:ClientAddressCeiling"] = "100",
        });
        await using (api.ConfigureAwait(true))
        {
            fixture.Logs.Clear();

            using ApiSession session = new(api, clientAddress: "203.0.113.115");
            using ApiSession neighbour = new(api, clientAddress: "203.0.113.116");

            using HttpResponseMessage first = await session.GetAsync(CountedPath).ConfigureAwait(true);
            using HttpResponseMessage second = await session.GetAsync(CountedPath).ConfigureAwait(true);
            using HttpResponseMessage rejected = await session.GetAsync(CountedPath).ConfigureAwait(true);
            using HttpResponseMessage other = await neighbour.GetAsync(CountedPath).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(rejected, HttpStatusCode.TooManyRequests, "rateLimit.general").ConfigureAwait(true);
            Assert.Equal(HttpStatusCode.NoContent, other.StatusCode);
            Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains("203.0.113.115", StringComparison.Ordinal));
        }
    }

    private static Dictionary<string, string?> UnreachableSettings(int anonymous)
    {
        return new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["ConnectionStrings:valkey"] = UnreachableValkey,
            ["RateLimiting:General:AnonymousPerClientAddress"] = anonymous.ToString(CultureInfo.InvariantCulture),
            ["RateLimiting:General:ClientAddressCeiling"] = "100",
        };
    }
}