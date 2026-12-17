using System.Net;
using System.Text.Json;

using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Api.Infrastructure.RateLimiting;

[Trait("Category", "Integration")]
public sealed class SignInOptionsRateLimitTests : IAsyncLifetime
{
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
    public async Task LoadingTheSignInPageDoesNotSpendTheSignInBudget()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["RateLimiting:SignIn:PermitLimit"] = "2",
            ["RateLimiting:SignInOptions:PermitLimit"] = "100",
        });
        await using (api.ConfigureAwait(true))
        {
            await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(true);

            using ApiSession session = new(api, clientAddress: "203.0.113.130");
            await session.RefreshAntiforgeryAsync().ConfigureAwait(true);

            for (int load = 0; load < 10; load++)
            {
                using HttpResponseMessage options = await session.PostAsync(SignInFlow.OptionsPath, new { }).ConfigureAwait(true);
                Assert.Equal(HttpStatusCode.OK, options.StatusCode);
            }

            using HttpResponseMessage first = await session.PostAsync(SignInFlow.SignInPath, new { credential = "invalid" }).ConfigureAwait(true);
            using HttpResponseMessage second = await session.PostAsync(SignInFlow.SignInPath, new { credential = "invalid" }).ConfigureAwait(true);
            using HttpResponseMessage third = await session.PostAsync(SignInFlow.SignInPath, new { credential = "invalid" }).ConfigureAwait(true);

            Assert.NotEqual(HttpStatusCode.TooManyRequests, first.StatusCode);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, second.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(third, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task SignInOptionsHaveTheirOwnLimit()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["RateLimiting:SignInOptions:PermitLimit"] = "2" });
        await using (api.ConfigureAwait(true))
        {
            await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(true);

            using ApiSession session = new(api, clientAddress: "203.0.113.131");
            await session.RefreshAntiforgeryAsync().ConfigureAwait(true);

            using HttpResponseMessage first = await session.PostAsync(SignInFlow.OptionsPath, new { }).ConfigureAwait(true);
            using HttpResponseMessage second = await session.PostAsync(SignInFlow.OptionsPath, new { }).ConfigureAwait(true);
            using HttpResponseMessage rejected = await session.PostAsync(SignInFlow.OptionsPath, new { }).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
            Assert.Equal(HttpStatusCode.OK, second.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(rejected, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task UnreachableValkeyAnswers503ForSignInOptions()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["ConnectionStrings:valkey"] = "127.0.0.1:1" });
        await using (api.ConfigureAwait(true))
        {
            await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(true);

            using ApiSession session = new(api, clientAddress: "203.0.113.132");
            await session.RefreshAntiforgeryAsync().ConfigureAwait(true);

            using HttpResponseMessage response = await session.PostAsync(SignInFlow.OptionsPath, new { }).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.ServiceUnavailable, "rateLimit.unavailable").ConfigureAwait(true);
        }
    }
}