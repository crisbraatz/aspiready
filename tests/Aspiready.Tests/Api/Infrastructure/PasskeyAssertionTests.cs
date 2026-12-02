extern alias ApiAssembly;

using System.Text.Json;

using ApiAssembly::Aspiready.Api.Infrastructure;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Aspiready.Tests.Api.Infrastructure;

[Trait("Category", "Integration")]
public sealed class PasskeyAssertionTests : IAsyncLifetime
{
    private const string MalformedCredential = "not a credential";

    private const string PasskeyStateCookie = "__Host-aspiready-passkey-state";

    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task OptionsWithoutAnAccountHaveNoAllowListAndRequireUserVerification()
    {
        using Scenario scenario = await Scenario.CreateAsync().ConfigureAwait(true);

        string options = await scenario.Ceremony.RunAsync(signInManager => signInManager.MakePasskeyRequestOptionsAsync(user: null)).ConfigureAwait(true);
        using JsonDocument document = JsonDocument.Parse(options);
        JsonElement root = document.RootElement;

        Assert.False(root.TryGetProperty("allowCredentials", out JsonElement allowList) && allowList.GetArrayLength() > 0);
        Assert.Equal("required", root.GetProperty("userVerification").GetString());
        Assert.Equal("localhost", root.GetProperty("rpId").GetString());
        Assert.True(scenario.Ceremony.Cookies.ContainsKey(PasskeyStateCookie));
    }

    [Fact]
    public async Task OptionsForAnAccountListOnlyItsCredentials()
    {
        using Scenario scenario = await Scenario.CreateAsync().ConfigureAwait(true);

        string options = await scenario.Ceremony.RunAsync(signInManager => signInManager.MakePasskeyRequestOptionsAsync(scenario.Account)).ConfigureAwait(true);
        using JsonDocument document = JsonDocument.Parse(options);
        List<string?> listed = [.. document.RootElement.GetProperty("allowCredentials").EnumerateArray().Select(entry => entry.GetProperty("id").GetString())];

        Assert.Equal([Base64Url(scenario.Authenticator.CredentialId)], listed);
    }

    [Fact]
    public async Task AnAssertionResolvesTheAccountFromTheUserHandleAndExposesUserVerification()
    {
        using Scenario scenario = await Scenario.CreateAsync().ConfigureAwait(true);
        string options = await scenario.Ceremony.RunAsync(signInManager => signInManager.MakePasskeyRequestOptionsAsync(user: null)).ConfigureAwait(true);
        string credential = scenario.Authenticator.Get(options, scenario.Account.Id.ToString(), signCount: 5);

        PasskeyAssertionResult<Account> result = await scenario.Ceremony.RunAsync(signInManager => signInManager.PerformPasskeyAssertionAsync(credential)).ConfigureAwait(true);

        Assert.True(result.Succeeded, result.Failure?.Message);
        Assert.Equal(scenario.Account.Id, result.User!.Id);
        Assert.True(result.Passkey!.IsUserVerified);
        Assert.Equal(5u, result.Passkey.SignCount);
        Assert.Equal(scenario.Authenticator.CredentialId, result.Passkey.CredentialId);
    }

    [Fact]
    public async Task AnAssertionWithoutUserVerificationDoesNotSucceed()
    {
        using Scenario scenario = await Scenario.CreateAsync().ConfigureAwait(true);
        string options = await scenario.Ceremony.RunAsync(signInManager => signInManager.MakePasskeyRequestOptionsAsync(user: null)).ConfigureAwait(true);
        string credential = scenario.Authenticator.Get(options, scenario.Account.Id.ToString(), userVerifiedOverride: false);

        PasskeyAssertionResult<Account> result = await scenario.Ceremony.RunAsync(signInManager => signInManager.PerformPasskeyAssertionAsync(credential)).ConfigureAwait(true);

        Assert.False(result.Succeeded);
        Assert.Contains("verif", result.Failure?.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AnAssertionForAnotherOriginFails()
    {
        using Scenario scenario = await Scenario.CreateAsync().ConfigureAwait(true);
        string options = await scenario.Ceremony.RunAsync(signInManager => signInManager.MakePasskeyRequestOptionsAsync(user: null)).ConfigureAwait(true);
        string credential = scenario.Authenticator.Get(options, scenario.Account.Id.ToString(), originOverride: "https://evil.example");

        PasskeyAssertionResult<Account> result = await scenario.Ceremony.RunAsync(signInManager => signInManager.PerformPasskeyAssertionAsync(credential)).ConfigureAwait(true);

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task AnAssertionForAnotherChallengeFails()
    {
        using Scenario scenario = await Scenario.CreateAsync().ConfigureAwait(true);
        string options = await scenario.Ceremony.RunAsync(signInManager => signInManager.MakePasskeyRequestOptionsAsync(user: null)).ConfigureAwait(true);
        string credential = scenario.Authenticator.Get(options, scenario.Account.Id.ToString(), challengeOverride: Base64Url(new byte[32]));

        PasskeyAssertionResult<Account> result = await scenario.Ceremony.RunAsync(signInManager => signInManager.PerformPasskeyAssertionAsync(credential)).ConfigureAwait(true);

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task AnAssertionWithoutOptionsThrowsInvalidOperation()
    {
        using Scenario scenario = await Scenario.CreateAsync().ConfigureAwait(true);
        string options = await scenario.Ceremony.RunAsync(signInManager => signInManager.MakePasskeyRequestOptionsAsync(user: null)).ConfigureAwait(true);
        string credential = scenario.Authenticator.Get(options, scenario.Account.Id.ToString());
        scenario.Ceremony.Forget(PasskeyStateCookie);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => scenario.Ceremony.RunAsync(signInManager => signInManager.PerformPasskeyAssertionAsync(credential))).ConfigureAwait(true);
    }

    [Fact]
    public async Task AMalformedCredentialDoesNotSucceed()
    {
        using Scenario scenario = await Scenario.CreateAsync().ConfigureAwait(true);
        _ = await scenario.Ceremony.RunAsync(signInManager => signInManager.MakePasskeyRequestOptionsAsync(user: null)).ConfigureAwait(true);

        PasskeyAssertionResult<Account> result = await scenario.Ceremony.RunAsync(signInManager => signInManager.PerformPasskeyAssertionAsync(MalformedCredential)).ConfigureAwait(true);

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task ReplayingAnAssertionWithTheRestoredStateSucceedsUntilTheUpdatedPasskeyIsStored()
    {
        using Scenario scenario = await Scenario.CreateAsync().ConfigureAwait(true);
        string options = await scenario.Ceremony.RunAsync(signInManager => signInManager.MakePasskeyRequestOptionsAsync(user: null)).ConfigureAwait(true);
        string stateCookie = scenario.Ceremony.Cookies[PasskeyStateCookie];
        string credential = scenario.Authenticator.Get(options, scenario.Account.Id.ToString(), signCount: 7);

        PasskeyAssertionResult<Account> first = await scenario.Ceremony.RunAsync(signInManager => signInManager.PerformPasskeyAssertionAsync(credential)).ConfigureAwait(true);
        bool cookieRemovedAfterUse = !scenario.Ceremony.Cookies.ContainsKey(PasskeyStateCookie);
        scenario.Ceremony.Restore(PasskeyStateCookie, stateCookie);
        PasskeyAssertionResult<Account> replay = await scenario.Ceremony.RunAsync(signInManager => signInManager.PerformPasskeyAssertionAsync(credential)).ConfigureAwait(true);

        Assert.True(first.Succeeded, first.Failure?.Message);
        Assert.True(cookieRemovedAfterUse);
        Assert.True(replay.Succeeded, replay.Failure?.Message);
    }

    [Fact]
    public async Task ReplayingAnAssertionAfterTheUpdatedPasskeyIsStoredFailsOnTheSignatureCounter()
    {
        using Scenario scenario = await Scenario.CreateAsync().ConfigureAwait(true);
        string options = await scenario.Ceremony.RunAsync(signInManager => signInManager.MakePasskeyRequestOptionsAsync(user: null)).ConfigureAwait(true);
        string stateCookie = scenario.Ceremony.Cookies[PasskeyStateCookie];
        string credential = scenario.Authenticator.Get(options, scenario.Account.Id.ToString(), signCount: 7);
        PasskeyAssertionResult<Account> first = await scenario.Ceremony.RunAsync(signInManager => signInManager.PerformPasskeyAssertionAsync(credential)).ConfigureAwait(true);
        Assert.True(first.Succeeded, first.Failure?.Message);
        _ = await scenario.Ceremony.RunAsync(async signInManager =>
        {
            Account account = await signInManager.UserManager.FindByIdAsync(scenario.Account.Id.ToString()).ConfigureAwait(false) ?? throw new InvalidOperationException();
            IdentityResult stored = await signInManager.UserManager.AddOrUpdatePasskeyAsync(account, first.Passkey!).ConfigureAwait(false);

            return stored.Succeeded;
        }).ConfigureAwait(true);
        scenario.Ceremony.Restore(PasskeyStateCookie, stateCookie);

        PasskeyAssertionResult<Account> replay = await scenario.Ceremony.RunAsync(signInManager => signInManager.PerformPasskeyAssertionAsync(credential)).ConfigureAwait(true);

        Assert.False(replay.Succeeded);
        Assert.Contains("counter", replay.Failure?.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task VerifyingAValidAssertionReturnsTheResultAndTheHashOfTheOptionsChallenge()
    {
        using Scenario scenario = await Scenario.CreateAsync().ConfigureAwait(true);
        string options = await scenario.Ceremony.RunAsync(signInManager => signInManager.MakePasskeyRequestOptionsAsync(user: null)).ConfigureAwait(true);
        string credential = scenario.Authenticator.Get(options, scenario.Account.Id.ToString(), signCount: 4);
        CaptureLogger logger = new();

        PasskeyAssertionVerification verification = await scenario.Ceremony.RunAsync(signInManager => PasskeyAssertion.VerifyAsync(credential, signInManager, logger)).ConfigureAwait(true);

        Assert.Equal(scenario.Account.Id, verification.Assertion!.User!.Id);
        Assert.True(verification.Assertion.Passkey!.IsUserVerified);
        Assert.Equal(WebAuthnChallengeHash.FromOptions(options), verification.ChallengeHash, StringComparer.Ordinal);
        Assert.Empty(logger.Messages);
    }

    [Fact]
    public async Task VerifyingARejectedAssertionLogsAFixedReasonNotTheIdentityMessage()
    {
        using Scenario scenario = await Scenario.CreateAsync().ConfigureAwait(true);
        string options = await scenario.Ceremony.RunAsync(signInManager => signInManager.MakePasskeyRequestOptionsAsync(user: null)).ConfigureAwait(true);
        string credential = scenario.Authenticator.Get(options, scenario.Account.Id.ToString(), userVerifiedOverride: false);
        CaptureLogger logger = new();

        PasskeyAssertionVerification verification = await scenario.Ceremony.RunAsync(signInManager => PasskeyAssertion.VerifyAsync(credential, signInManager, logger)).ConfigureAwait(true);

        Assert.Null(verification.Assertion);
        Assert.Equal(WebAuthnChallengeHash.FromOptions(options), verification.ChallengeHash, StringComparer.Ordinal);
        Assert.Equal(["Passkey assertion refused: assertion_rejected"], logger.Messages);
    }

    [Fact]
    public async Task VerifyingWithoutACeremonyKeepsTheChallengeHashAndLogsAFixedReason()
    {
        using Scenario scenario = await Scenario.CreateAsync().ConfigureAwait(true);
        string options = await scenario.Ceremony.RunAsync(signInManager => signInManager.MakePasskeyRequestOptionsAsync(user: null)).ConfigureAwait(true);
        string credential = scenario.Authenticator.Get(options, scenario.Account.Id.ToString());
        scenario.Ceremony.Forget(PasskeyStateCookie);
        CaptureLogger logger = new();

        PasskeyAssertionVerification verification = await scenario.Ceremony.RunAsync(signInManager => PasskeyAssertion.VerifyAsync(credential, signInManager, logger)).ConfigureAwait(true);

        Assert.Null(verification.Assertion);
        Assert.NotNull(verification.ChallengeHash);
        Assert.Equal(["Passkey assertion refused: no_ceremony"], logger.Messages);
    }

    [Fact]
    public async Task VerifyingAnUnusableCredentialReturnsNoHashAndNoAssertion()
    {
        using Scenario scenario = await Scenario.CreateAsync().ConfigureAwait(true);
        _ = await scenario.Ceremony.RunAsync(signInManager => signInManager.MakePasskeyRequestOptionsAsync(user: null)).ConfigureAwait(true);
        CaptureLogger logger = new();
        string[] credentials = [string.Empty, "   ", MalformedCredential, new string('x', PasskeyAssertion.MaxCredentialLength + 1)];

        foreach (string credential in credentials)
        {
            PasskeyAssertionVerification verification = await scenario.Ceremony.RunAsync(signInManager => PasskeyAssertion.VerifyAsync(credential, signInManager, logger)).ConfigureAwait(true);

            Assert.Null(verification.Assertion);
            Assert.Null(verification.ChallengeHash);
        }

        Assert.Equal(credentials.Length, logger.Messages.Count);
        Assert.All(logger.Messages, message => Assert.StartsWith("Passkey assertion refused: ", message, StringComparison.Ordinal));
    }

    private static string Base64Url(byte[] value)
    {
        return System.Buffers.Text.Base64Url.EncodeToString(value);
    }

    private sealed class CaptureLogger : ILogger
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            ArgumentNullException.ThrowIfNull(formatter);

            Messages.Add(formatter(state, exception));
        }
    }

    private sealed class Scenario : IDisposable
    {
        private Scenario(PasskeyCeremony ceremony, SoftwareAuthenticator authenticator, Account account)
        {
            Ceremony = ceremony;
            Authenticator = authenticator;
            Account = account;
        }

        public PasskeyCeremony Ceremony { get; }

        public SoftwareAuthenticator Authenticator { get; }

        public Account Account { get; }

        public static async Task<Scenario> CreateAsync()
        {
            IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
            SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(false);
            ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
            SoftwareAuthenticator authenticator = new();

            using (ApiSession session = new(api))
            {
                using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(false);
                string options = await InvitationFlow.CreateOptionsAsync(session, "Ana Installer").ConfigureAwait(false);
                using HttpResponseMessage accepted = await InvitationFlow.AcceptAsync(session, "Ana Installer", authenticator.Create(options)).ConfigureAwait(false);
                Assert.True(accepted.IsSuccessStatusCode);
            }

            PlatformDbContext platform = PlatformData.Open(fixture);
            await using (platform.ConfigureAwait(false))
            {
                Account account = await platform.Set<Account>().SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

                return new Scenario(new PasskeyCeremony(api.Services), authenticator, account);
            }
        }

        public void Dispose()
        {
            Authenticator.Dispose();
        }
    }
}