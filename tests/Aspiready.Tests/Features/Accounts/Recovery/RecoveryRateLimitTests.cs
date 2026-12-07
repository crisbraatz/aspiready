using System.Globalization;
using System.Net;
using System.Text.Json;

using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Accounts.Recovery;

[Trait("Category", "Integration")]
public sealed class RecoveryRateLimitTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await RecoveryFlow.PrepareAsync(await IntegrationFixture.GetSharedAsync().ConfigureAwait(false)).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task StartingAndResendingShareTheRequestsCounterAndTheOtherCountersAreUntouched()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await LimitedApiAsync(fixture, "RecoveryRequests", permitLimit: 2);
        await using (api.ConfigureAwait(true))
        {
            using ApiSession session = new(api, clientAddress: "203.0.113.110");

            using HttpResponseMessage first = await RecoveryFlow.StartAsync(session, "first@example.test").ConfigureAwait(true);
            using HttpResponseMessage resend = await RecoveryFlow.ResendAsync(session).ConfigureAwait(true);
            using HttpResponseMessage limited = await RecoveryFlow.StartAsync(session, "second@example.test").ConfigureAwait(true);
            using HttpResponseMessage proof = await RecoveryFlow.ProofAsync(session, "042917", "AAAA-BBBB-CCCC-DDDD-EEEE-FFFF-GGGG-HHHH").ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
            using JsonDocument tooSoon = await ProblemAssert.HoldsAsync(resend, HttpStatusCode.TooManyRequests, "recovery.resendTooSoon").ConfigureAwait(true);
            await AssertLimitedAsync(limited, 30).ConfigureAwait(true);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, proof.StatusCode);
        }
    }

    [Fact]
    public async Task TheVerificationCounterLimitsTheProofRoute()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await LimitedApiAsync(fixture, "RecoveryVerification", permitLimit: 2);
        await using (api.ConfigureAwait(true))
        {
            using ApiSession session = new(api, clientAddress: "203.0.113.111");

            using HttpResponseMessage first = await RecoveryFlow.ProofAsync(session, "042917", "AAAA-BBBB-CCCC-DDDD-EEEE-FFFF-GGGG-HHHH").ConfigureAwait(true);
            using HttpResponseMessage second = await RecoveryFlow.ProofAsync(session, "042917", "AAAA-BBBB-CCCC-DDDD-EEEE-FFFF-GGGG-HHHH").ConfigureAwait(true);
            using HttpResponseMessage limited = await RecoveryFlow.ProofAsync(session, "042917", "AAAA-BBBB-CCCC-DDDD-EEEE-FFFF-GGGG-HHHH").ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.BadRequest, first.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
            await AssertLimitedAsync(limited, 30).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task EveryRouteOfTheSessionGroupSharesTheSessionCounter()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await LimitedApiAsync(fixture, "RecoverySession", permitLimit: 3);
        await using (api.ConfigureAwait(true))
        {
            using ApiSession session = new(api, clientAddress: "203.0.113.112");

            using HttpResponseMessage state = await session.GetAsync(RecoveryFlow.Path).ConfigureAwait(true);
            using HttpResponseMessage options = await RecoveryFlow.PasskeyOptionsAsync(session).ConfigureAwait(true);
            using HttpResponseMessage totp = await RecoveryFlow.StartTotpAsync(session).ConfigureAwait(true);
            using HttpResponseMessage limitedPasskey = await RecoveryFlow.RegisterPasskeyAsync(session, "{}").ConfigureAwait(true);
            using HttpResponseMessage limitedCompletion = await RecoveryFlow.CompleteAsync(session).ConfigureAwait(true);
            using HttpResponseMessage limitedCancel = await RecoveryFlow.DeleteAsync(session).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.BadRequest, state.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, options.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, totp.StatusCode);
            await AssertLimitedAsync(limitedPasskey, 30).ConfigureAwait(true);
            await AssertLimitedAsync(limitedCompletion, 30).ConfigureAwait(true);
            await AssertLimitedAsync(limitedCancel, 30).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task TheTotpConfirmationUsesTheTotpVerificationCounter()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await LimitedApiAsync(fixture, "TotpVerification", permitLimit: 2);
        await using (api.ConfigureAwait(true))
        {
            using ApiSession session = new(api, clientAddress: "203.0.113.113");

            using HttpResponseMessage first = await RecoveryFlow.ConfirmTotpAsync(session, "123456").ConfigureAwait(true);
            using HttpResponseMessage second = await RecoveryFlow.ConfirmTotpAsync(session, "123456").ConfigureAwait(true);
            using HttpResponseMessage limited = await RecoveryFlow.ConfirmTotpAsync(session, "123456").ConfigureAwait(true);
            using HttpResponseMessage otherAddress = await ConfirmFromAsync(api, "203.0.113.114").ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.BadRequest, first.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
            await AssertLimitedAsync(limited, 30).ConfigureAwait(true);
            Assert.Equal(HttpStatusCode.BadRequest, otherAddress.StatusCode);
        }
    }

    [Fact]
    public async Task TheEmailLimitIsSilentTheAnswerStaysTheSameAndNoMoreCodesAreQueued()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        _ = await RecoveryFlow.CreateAccountAsync(api, fixture, "limited@example.test").ConfigureAwait(true);
        List<(HttpStatusCode Status, string[] Properties, bool HasRetryAfter)> answers = [];

        for (int attempt = 0; attempt < 5; attempt++)
        {
            answers.Add(await AnswerAsync(api, "limited@example.test").ConfigureAwait(true));
        }

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.Accepted, answer.Status));
        Assert.All(answers, answer => Assert.False(answer.HasRetryAfter));
        _ = Assert.Single(answers.Select(answer => string.Join(',', answer.Properties)).Distinct(StringComparer.Ordinal));
        await RecoveryFlow.AssertQueuedCodeEmailsAsync(fixture, 3).ConfigureAwait(true);
        Assert.Equal(5, (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Count);
    }

    [Fact]
    public async Task AnUnreachableLimiterAnswers503OnEveryRecoveryRouteAndNothingIsCreated()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["ConnectionStrings:valkey"] = "127.0.0.1:1" });
        await using (api.ConfigureAwait(true))
        {
            await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(true);
            using ApiSession session = new(api, clientAddress: "203.0.113.115");

            HttpResponseMessage[] responses =
            [
                await RecoveryFlow.StartAsync(session, "unreachable@example.test").ConfigureAwait(true),
                await RecoveryFlow.ResendAsync(session).ConfigureAwait(true),
                await RecoveryFlow.ProofAsync(session, "042917", "AAAA-BBBB-CCCC-DDDD-EEEE-FFFF-GGGG-HHHH").ConfigureAwait(true),
                await session.GetAsync(RecoveryFlow.Path).ConfigureAwait(true),
                await RecoveryFlow.PasskeyOptionsAsync(session).ConfigureAwait(true),
                await RecoveryFlow.StartTotpAsync(session).ConfigureAwait(true),
                await RecoveryFlow.ConfirmTotpAsync(session, "123456").ConfigureAwait(true),
                await RecoveryFlow.CompleteAsync(session).ConfigureAwait(true),
            ];

            try
            {
                foreach (HttpResponseMessage response in responses)
                {
                    using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.ServiceUnavailable, "rateLimit.unavailable").ConfigureAwait(true);
                }
            }
            finally
            {
                foreach (HttpResponseMessage response in responses)
                {
                    response.Dispose();
                }
            }

            Assert.Empty(await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true));
            Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains("203.0.113.115", StringComparison.Ordinal) || message.Contains("unreachable@example.test", StringComparison.OrdinalIgnoreCase));
        }
    }

    private static async Task AssertLimitedAsync(HttpResponseMessage response, int maxRetryAfter)
    {
        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(false);
        int retryAfter = int.Parse(response.Headers.GetValues("Retry-After").Single(), CultureInfo.InvariantCulture);

        Assert.InRange(retryAfter, 1, maxRetryAfter);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    private static async Task<HttpResponseMessage> ConfirmFromAsync(ApiFactory api, string address)
    {
        using ApiSession session = new(api, clientAddress: address);

        return await RecoveryFlow.ConfirmTotpAsync(session, "123456").ConfigureAwait(false);
    }

    private static async Task<(HttpStatusCode Status, string[] Properties, bool HasRetryAfter)> AnswerAsync(ApiFactory api, string email)
    {
        using ApiSession session = new(api, clientAddress: "203.0.113.116");
        using HttpResponseMessage response = await RecoveryFlow.StartAsync(session, email).ConfigureAwait(false);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false));

        return (response.StatusCode, [.. body.RootElement.EnumerateObject().Select(property => property.Name)], response.Headers.Contains("Retry-After"));
    }

    private static async Task<ApiFactory> LimitedApiAsync(IntegrationFixture fixture, string policy, int permitLimit)
    {
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [$"RateLimiting:{policy}:PermitLimit"] = permitLimit.ToString(CultureInfo.InvariantCulture),
            [$"RateLimiting:{policy}:Window"] = "00:00:30",
        });

        await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(false);

        return api;
    }
}