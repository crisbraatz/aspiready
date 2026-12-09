extern alias ApiAssembly;

using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Text.Json;

using ApiAssembly::Aspiready.Api.Infrastructure.RateLimiting;

using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Aspiready.Tests.Api.Infrastructure.RateLimiting;

[Trait("Category", "Integration")]
public sealed class ValkeyRateLimitTests : IAsyncLifetime
{
    private const string LimitedPath = "/api/invitations/current";

    private const string ExchangePath = "/api/invitations/exchange";

    private const RateLimitPartitions ClientAndAccount = RateLimitPartitions.ClientAddress | RateLimitPartitions.Account;

    private static readonly object Allowed = new();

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

    [Fact]
    public async Task TheAccountPartitionLimitsOneAccountAcrossDifferentClientAddresses()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = TotpApi(fixture, permitLimit: 2, window: "00:00:30");
        await using (api.ConfigureAwait(true))
        {
            Guid account = Guid.CreateVersion7();

            int first = await InvokeAsync(api, ClientAndAccount, "203.0.113.20", account).ConfigureAwait(true);
            int second = await InvokeAsync(api, ClientAndAccount, "203.0.113.21", account).ConfigureAwait(true);
            int third = await InvokeAsync(api, ClientAndAccount, "203.0.113.22", account).ConfigureAwait(true);
            int otherAccount = await InvokeAsync(api, ClientAndAccount, "203.0.113.23", Guid.CreateVersion7()).ConfigureAwait(true);

            Assert.Equal([StatusCodes.Status200OK, StatusCodes.Status200OK, StatusCodes.Status429TooManyRequests, StatusCodes.Status200OK], [first, second, third, otherAccount]);
        }
    }

    [Fact]
    public async Task TheClientAddressPartitionLimitsOneAddressAcrossDifferentAccounts()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = TotpApi(fixture, permitLimit: 2, window: "00:00:30");
        await using (api.ConfigureAwait(true))
        {
            int first = await InvokeAsync(api, ClientAndAccount, "203.0.113.30", Guid.CreateVersion7()).ConfigureAwait(true);
            int second = await InvokeAsync(api, ClientAndAccount, "203.0.113.30", Guid.CreateVersion7()).ConfigureAwait(true);
            int third = await InvokeAsync(api, ClientAndAccount, "203.0.113.30", Guid.CreateVersion7()).ConfigureAwait(true);
            int otherAddress = await InvokeAsync(api, ClientAndAccount, "203.0.113.31", Guid.CreateVersion7()).ConfigureAwait(true);

            Assert.Equal([StatusCodes.Status200OK, StatusCodes.Status200OK, StatusCodes.Status429TooManyRequests, StatusCodes.Status200OK], [first, second, third, otherAddress]);
        }
    }

    [Fact]
    public async Task WithoutAnAccountOnlyTheClientAddressIsCounted()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = TotpApi(fixture, permitLimit: 1, window: "00:00:30");
        await using (api.ConfigureAwait(true))
        {
            int first = await InvokeAsync(api, ClientAndAccount, "203.0.113.40", accountId: null).ConfigureAwait(true);
            int second = await InvokeAsync(api, ClientAndAccount, "203.0.113.40", accountId: null).ConfigureAwait(true);
            int otherAddress = await InvokeAsync(api, ClientAndAccount, "203.0.113.41", accountId: null).ConfigureAwait(true);

            Assert.Equal([StatusCodes.Status200OK, StatusCodes.Status429TooManyRequests, StatusCodes.Status200OK], [first, second, otherAddress]);
        }
    }

    [Fact]
    public async Task AnAccountPolicyThatAsksOnlyForTheClientAddressIgnoresTheAccount()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = TotpApi(fixture, permitLimit: 1, window: "00:00:30");
        await using (api.ConfigureAwait(true))
        {
            Guid account = Guid.CreateVersion7();

            int first = await InvokeAsync(api, RateLimitPartitions.ClientAddress, "203.0.113.50", account).ConfigureAwait(true);
            int otherAddressSameAccount = await InvokeAsync(api, RateLimitPartitions.ClientAddress, "203.0.113.51", account).ConfigureAwait(true);

            Assert.Equal(StatusCodes.Status200OK, first);
            Assert.Equal(StatusCodes.Status200OK, otherAddressSameAccount);
        }
    }

    [Fact]
    public async Task WhenBothPartitionsAreExhaustedRetryAfterIsTheLargestRemainingTime()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = TotpApi(fixture, permitLimit: 1, window: "00:00:30");
        await using (api.ConfigureAwait(true))
        {
            Guid olderAccount = Guid.CreateVersion7();
            _ = await InvokeAsync(api, ClientAndAccount, "203.0.113.60", olderAccount).ConfigureAwait(true);
            await Task.Delay(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken).ConfigureAwait(true);
            _ = await InvokeAsync(api, ClientAndAccount, "203.0.113.61", Guid.CreateVersion7()).ConfigureAwait(true);

            (int status, int? retryAfter) = await InvokeWithRetryAfterAsync(api, ClientAndAccount, "203.0.113.61", olderAccount).ConfigureAwait(true);

            Assert.Equal(StatusCodes.Status429TooManyRequests, status);
            Assert.InRange(retryAfter!.Value, 29, 30);
        }
    }

    [Fact]
    public async Task UnreachableValkeyAnswers503ForAnAccountPartitionedPolicy()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["ConnectionStrings:valkey"] = "127.0.0.1:1" });
        await using (api.ConfigureAwait(true))
        {
            int status = await InvokeAsync(api, ClientAndAccount, "203.0.113.70", Guid.CreateVersion7()).ConfigureAwait(true);

            Assert.Equal(StatusCodes.Status503ServiceUnavailable, status);
        }
    }

    [Fact]
    public async Task TheEmailPartitionLimitsOneEmailHashAndKeepsOthersApart()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["RateLimiting:RecoveryEmail:PermitLimit"] = "2",
            ["RateLimiting:RecoveryEmail:Window"] = "00:00:30",
        });
        await using (api.ConfigureAwait(true))
        {
            ValkeyRateLimiter limiter = api.Services.GetRequiredService<ValkeyRateLimiter>();
            string emailHash = Guid.CreateVersion7().ToString("N");

            RateLimitDecision first = await limiter.AcquireForEmailAsync(RateLimitPolicies.RecoveryEmail, emailHash, TestContext.Current.CancellationToken).ConfigureAwait(true);
            RateLimitDecision second = await limiter.AcquireForEmailAsync(RateLimitPolicies.RecoveryEmail, emailHash, TestContext.Current.CancellationToken).ConfigureAwait(true);
            RateLimitDecision third = await limiter.AcquireForEmailAsync(RateLimitPolicies.RecoveryEmail, emailHash, TestContext.Current.CancellationToken).ConfigureAwait(true);
            RateLimitDecision other = await limiter.AcquireForEmailAsync(RateLimitPolicies.RecoveryEmail, Guid.CreateVersion7().ToString("N"), TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal([true, true, false, true], [first.Allowed, second.Allowed, third.Allowed, other.Allowed]);
            Assert.InRange(third.RetryAfterSeconds, 1, 30);
        }
    }

    [Fact]
    public async Task PolicyOptionsCanBeOverriddenPerPolicy()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["RateLimiting:SignIn:PermitLimit"] = "7",
            ["RateLimiting:Grants:Window"] = "00:01:00",
        });
        await using (api.ConfigureAwait(true))
        {
            RateLimitingOptions options = api.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<RateLimitingOptions>>().Value;

            Assert.Equal(7, options.SignIn.PermitLimit);
            Assert.Equal(10, options.TotpVerification.PermitLimit);
            Assert.Equal(20, options.Grants.PermitLimit);
            Assert.Equal(TimeSpan.FromMinutes(1), options.Grants.Window);
        }
    }

    private static ApiFactory TotpApi(IntegrationFixture fixture, int permitLimit, string window)
    {
        return fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["RateLimiting:TotpVerification:PermitLimit"] = permitLimit.ToString(CultureInfo.InvariantCulture),
            ["RateLimiting:TotpVerification:Window"] = window,
        });
    }

    private static async Task<int> InvokeAsync(ApiFactory api, RateLimitPartitions partitions, string clientAddress, Guid? accountId)
    {
        (int status, _) = await InvokeWithRetryAfterAsync(api, partitions, clientAddress, accountId).ConfigureAwait(false);

        return status;
    }

    private static async Task<(int Status, int? RetryAfter)> InvokeWithRetryAfterAsync(ApiFactory api, RateLimitPartitions partitions, string clientAddress, Guid? accountId)
    {
        RateLimitEndpointFilter filter = new(
            RateLimitPolicies.TotpVerification,
            partitions,
            api.Services.GetRequiredService<ValkeyRateLimiter>(),
            [new SessionRateLimitAccountSource()],
            api.Services.GetRequiredService<IRateLimitOrganizationSource>(),
            api.Services.GetRequiredService<ILogger<RateLimitEndpointFilter>>());
        DefaultHttpContext httpContext = new();
        httpContext.Connection.RemoteIpAddress = IPAddress.Parse(clientAddress);

        if (accountId is not null)
        {
            httpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, accountId.Value.ToString())], "test"));
        }

        object? result = await filter.InvokeAsync(new DefaultEndpointFilterInvocationContext(httpContext), _ => ValueTask.FromResult<object?>(Allowed)).ConfigureAwait(false);

        if (ReferenceEquals(result, Allowed))
        {
            return (StatusCodes.Status200OK, null);
        }

        int status = ((ProblemHttpResult)result!).StatusCode;
        int? retryAfter = httpContext.Response.Headers.RetryAfter.Count == 0 ? null : int.Parse(httpContext.Response.Headers.RetryAfter.ToString(), CultureInfo.InvariantCulture);

        return (status, retryAfter);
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