using System.Globalization;
using System.Net;
using System.Text.Json;

using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Api.Infrastructure.RateLimiting;

[Trait("Category", "Integration")]
public sealed class GeneralRateLimitTests : IAsyncLifetime
{
    private const string CountedPath = "/api/antiforgery/token";

    private const string ProfilePath = "/api/account/profile";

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
    public async Task AnonymousRequestsBeyondTheLimitGet429WithTheGeneralCodeAndRetryAfter()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(Limits(anonymous: 3, ceiling: 100));
        await using (api.ConfigureAwait(true))
        {
            await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(true);

            using ApiSession session = new(api, clientAddress: "203.0.113.10");
            using ApiSession neighbour = new(api, clientAddress: "203.0.113.11");

            for (int attempt = 0; attempt < 3; attempt++)
            {
                using HttpResponseMessage allowed = await session.GetAsync(CountedPath).ConfigureAwait(true);
                Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
            }

            using HttpResponseMessage rejected = await session.GetAsync(CountedPath).ConfigureAwait(true);
            using HttpResponseMessage other = await neighbour.GetAsync(CountedPath).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(rejected, HttpStatusCode.TooManyRequests, "rateLimit.general").ConfigureAwait(true);
            Assert.InRange(RetryAfterSeconds(rejected), 1, 60);
            Assert.Equal(HttpStatusCode.NoContent, other.StatusCode);
        }
    }

    [Fact]
    public async Task UnmatchedApiPathsAreCounted()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(Limits(anonymous: 2, ceiling: 100));
        await using (api.ConfigureAwait(true))
        {
            await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(true);

            using ApiSession session = new(api, clientAddress: "203.0.113.20");

            using HttpResponseMessage first = await session.GetAsync("/api/no-such-route").ConfigureAwait(true);
            using HttpResponseMessage second = await session.GetAsync("/api/other/missing").ConfigureAwait(true);
            using HttpResponseMessage third = await session.GetAsync("/api/no-such-route").ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.NotFound, first.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, second.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(third, HttpStatusCode.TooManyRequests, "rateLimit.general").ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task ASpoofedForwardedForValueDoesNotChangeTheClientAddress()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Dictionary<string, string?> settings = Limits(anonymous: 2, ceiling: 100);
        settings["ForwardedHeaders:ForwardLimit"] = "1";
        ApiFactory api = fixture.CreateApi(settings);
        await using (api.ConfigureAwait(true))
        {
            await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(true);

            using ApiSession first = new(api, clientAddress: "192.0.2.1, 203.0.113.30");
            using ApiSession second = new(api, clientAddress: "192.0.2.2, 203.0.113.30");
            using ApiSession third = new(api, clientAddress: "192.0.2.3, 203.0.113.30");

            using HttpResponseMessage one = await first.GetAsync(CountedPath).ConfigureAwait(true);
            using HttpResponseMessage two = await second.GetAsync(CountedPath).ConfigureAwait(true);
            using HttpResponseMessage rejected = await third.GetAsync(CountedPath).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.NoContent, one.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, two.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(rejected, HttpStatusCode.TooManyRequests, "rateLimit.general").ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task AddressesInOneIpv6Slash64ShareACounter()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(Limits(anonymous: 2, ceiling: 100));
        await using (api.ConfigureAwait(true))
        {
            await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(true);

            using ApiSession first = new(api, clientAddress: "2001:db8:1:2::1");
            using ApiSession second = new(api, clientAddress: "2001:db8:1:2:ffff:ffff:ffff:ffff");
            using ApiSession third = new(api, clientAddress: "2001:db8:1:2:abcd::3");
            using ApiSession otherNetwork = new(api, clientAddress: "2001:db8:1:3::1");

            using HttpResponseMessage one = await first.GetAsync(CountedPath).ConfigureAwait(true);
            using HttpResponseMessage two = await second.GetAsync(CountedPath).ConfigureAwait(true);
            using HttpResponseMessage rejected = await third.GetAsync(CountedPath).ConfigureAwait(true);
            using HttpResponseMessage other = await otherNetwork.GetAsync(CountedPath).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.NoContent, one.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, two.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(rejected, HttpStatusCode.TooManyRequests, "rateLimit.general").ConfigureAwait(true);
            Assert.Equal(HttpStatusCode.NoContent, other.StatusCode);
        }
    }

    [Fact]
    public async Task TheCeilingLimitsOneAddressAcrossAccounts()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(Limits(anonymous: 5, ceiling: 5));
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount first = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "ceiling-first@example.test", platformAdministrator: false).ConfigureAwait(true);
            using SeededAccount second = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "ceiling-second@example.test", platformAdministrator: false).ConfigureAwait(true);

            using HttpResponseMessage one = await first.Session.GetAsync(ProfilePath).ConfigureAwait(true);
            using HttpResponseMessage two = await second.Session.GetAsync(ProfilePath).ConfigureAwait(true);
            using HttpResponseMessage three = await first.Session.GetAsync(ProfilePath).ConfigureAwait(true);
            using HttpResponseMessage rejected = await second.Session.GetAsync(ProfilePath).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.OK, one.StatusCode);
            Assert.Equal(HttpStatusCode.OK, two.StatusCode);
            Assert.Equal(HttpStatusCode.OK, three.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(rejected, HttpStatusCode.TooManyRequests, "rateLimit.general").ConfigureAwait(true);
            Assert.InRange(RetryAfterSeconds(rejected), 1, 60);
        }
    }

    [Fact]
    public async Task EachAccountHasItsOwnCounterOnTheSameAddress()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Dictionary<string, string?> settings = Limits(anonymous: 100, ceiling: 100);
        settings["RateLimiting:General:Account"] = "4";
        ApiFactory api = fixture.CreateApi(settings);
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount first = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "own-first@example.test", platformAdministrator: false).ConfigureAwait(true);
            using SeededAccount second = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "own-second@example.test", platformAdministrator: false).ConfigureAwait(true);

            for (int attempt = 0; attempt < 3; attempt++)
            {
                using HttpResponseMessage allowed = await first.Session.GetAsync(ProfilePath).ConfigureAwait(true);
                Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
            }

            using HttpResponseMessage rejected = await first.Session.GetAsync(ProfilePath).ConfigureAwait(true);
            using HttpResponseMessage other = await second.Session.GetAsync(ProfilePath).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(rejected, HttpStatusCode.TooManyRequests, "rateLimit.general").ConfigureAwait(true);
            Assert.Equal(HttpStatusCode.OK, other.StatusCode);
        }
    }

    [Fact]
    public async Task HealthDocsAndOpenApiAreNeitherCountedNorLimited()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Dictionary<string, string?> settings = Limits(anonymous: 1, ceiling: 1);
        settings["ApiReference:Enabled"] = "true";
        ApiFactory api = fixture.CreateApi(settings);
        await using (api.ConfigureAwait(true))
        {
            await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(true);

            using ApiSession session = new(api, clientAddress: "203.0.113.40");

            foreach (string path in new[] { "/health/live", "/health/ready", "/api/docs", "/api/openapi/v1.json" })
            {
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    using HttpResponseMessage response = await session.GetAsync(path).ConfigureAwait(true);
                    Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
                    Assert.NotEqual(HttpStatusCode.NotFound, response.StatusCode);
                }
            }

            using HttpResponseMessage counted = await session.GetAsync(CountedPath).ConfigureAwait(true);
            using HttpResponseMessage rejected = await session.GetAsync(CountedPath).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.NoContent, counted.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(rejected, HttpStatusCode.TooManyRequests, "rateLimit.general").ConfigureAwait(true);
        }
    }

    private static Dictionary<string, string?> Limits(int anonymous, int ceiling)
    {
        return new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["RateLimiting:General:AnonymousPerClientAddress"] = anonymous.ToString(CultureInfo.InvariantCulture),
            ["RateLimiting:General:ClientAddressCeiling"] = ceiling.ToString(CultureInfo.InvariantCulture),
        };
    }

    private static int RetryAfterSeconds(HttpResponseMessage response)
    {
        return int.Parse(response.Headers.GetValues("Retry-After").Single(), CultureInfo.InvariantCulture);
    }
}