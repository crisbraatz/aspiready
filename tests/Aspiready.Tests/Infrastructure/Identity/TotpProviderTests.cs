using Aspiready.Core.Features.Accounts;
using Aspiready.Tests.Support;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Aspiready.Tests.Infrastructure.Identity;

[Trait("Category", "Integration")]
public sealed class TotpProviderTests : IAsyncLifetime
{
    private const int AcceptedStepsEachSide = 2;

    private const int MaximumStepsChecked = 3;

    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task OnlyTheAuthenticatorTokenProviderIsRegistered()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);

        IdentityOptions options = api.Services.GetRequiredService<IOptions<IdentityOptions>>().Value;

        Assert.Equal(TokenOptions.DefaultAuthenticatorProvider, options.Tokens.AuthenticatorTokenProvider, StringComparer.Ordinal);
        Assert.Equal(TokenOptions.DefaultAuthenticatorProvider, Assert.Single(options.Tokens.ProviderMap.Keys), StringComparer.Ordinal);
    }

    [Fact]
    public async Task ACurrentCodeVerifiesAndAWrongCodeDoesNot()
    {
        (IServiceProvider services, Guid accountId, string key) = await PrepareAsync().ConfigureAwait(true);
        string valid = TotpGenerator.Generate(key, DateTimeOffset.UtcNow);
        string wrong = string.Equals(valid, "000000", StringComparison.Ordinal) ? "000001" : "000000";

        Assert.True(await VerifyAsync(services, accountId, valid).ConfigureAwait(true));
        Assert.False(await VerifyAsync(services, accountId, wrong).ConfigureAwait(true));
    }

    [Fact]
    public async Task TheAcceptanceWindowIsTwoThirtySecondStepsOnEachSide()
    {
        (IServiceProvider services, Guid accountId, string key) = await PrepareAsync().ConfigureAwait(true);
        Dictionary<int, bool> accepted = [];

        for (int attempt = 0; attempt < 3; attempt++)
        {
            long stepBefore = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / TotpGenerator.StepSeconds;
            accepted.Clear();

            for (int offset = -MaximumStepsChecked; offset <= MaximumStepsChecked; offset++)
            {
                string code = TotpGenerator.Generate(key, DateTimeOffset.UtcNow.AddSeconds(offset * TotpGenerator.StepSeconds));
                accepted[offset] = await VerifyAsync(services, accountId, code).ConfigureAwait(true);
            }

            if (stepBefore == DateTimeOffset.UtcNow.ToUnixTimeSeconds() / TotpGenerator.StepSeconds)
            {
                break;
            }
        }

        for (int offset = -MaximumStepsChecked; offset <= MaximumStepsChecked; offset++)
        {
            Assert.Equal(Math.Abs(offset) <= AcceptedStepsEachSide, accepted[offset]);
        }
    }

    [Fact]
    public async Task TheProviderReadsTheSystemClockNotTheTimeProvider()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        (IServiceProvider services, Guid accountId, string key) = await PrepareAsync().ConfigureAwait(true);
        string codeForTheFakeClock = TotpGenerator.Generate(key, fixture.Time.GetUtcNow());

        bool accepted = await VerifyAsync(services, accountId, codeForTheFakeClock).ConfigureAwait(true);

        Assert.False(accepted);
    }

    [Fact]
    public async Task AValidCodeIsAcceptedAgainInsideItsWindow()
    {
        (IServiceProvider services, Guid accountId, string key) = await PrepareAsync().ConfigureAwait(true);
        string code = TotpGenerator.Generate(key, DateTimeOffset.UtcNow);

        bool first = await VerifyAsync(services, accountId, code).ConfigureAwait(true);
        bool second = await VerifyAsync(services, accountId, code).ConfigureAwait(true);

        Assert.True(first);
        Assert.True(second);
    }

    private static async Task<(IServiceProvider Services, Guid AccountId, string Key)> PrepareAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services).ConfigureAwait(false);
        string key = await PlatformScope.RunAsync(api.Services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();
            Account account = (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;
            IdentityResult reset = await users.ResetAuthenticatorKeyAsync(account).ConfigureAwait(false);
            Assert.True(reset.Succeeded);

            return (await users.GetAuthenticatorKeyAsync(account).ConfigureAwait(false))!;
        }).ConfigureAwait(false);

        return (api.Services, accountId, key);
    }

    private static async Task<bool> VerifyAsync(IServiceProvider services, Guid accountId, string code)
    {
        return await PlatformScope.RunAsync(services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();
            Account account = (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;

            return await users.VerifyTwoFactorTokenAsync(account, users.Options.Tokens.AuthenticatorTokenProvider, code).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }
}