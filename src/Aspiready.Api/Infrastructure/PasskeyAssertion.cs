using System.Diagnostics.CodeAnalysis;

using Aspiready.Core.Features.Accounts;

using Microsoft.AspNetCore.Identity;

namespace Aspiready.Api.Infrastructure;

internal static partial class PasskeyAssertion
{
    public const int MaxCredentialLength = 65536;

    private const string CredentialUnusable = "credential_unusable";

    private const string NoChallenge = "no_challenge";

    private const string NoCeremony = "no_ceremony";

    private const string AssertionRejected = "assertion_rejected";

    public static bool IsUsable([NotNullWhen(true)] string? credential)
    {
        return !string.IsNullOrWhiteSpace(credential) && credential.Length <= MaxCredentialLength;
    }

    public static async Task<PasskeyAssertionVerification> VerifyAsync(string? credential, SignInManager<Account> signInManager, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(signInManager);
        ArgumentNullException.ThrowIfNull(logger);

        if (!IsUsable(credential))
        {
            LogRefused(logger, CredentialUnusable);

            return PasskeyAssertionVerification.Refused(challengeHash: null);
        }

        string? challengeHash = WebAuthnChallengeHash.FromCredential(credential);

        if (challengeHash is null)
        {
            LogRefused(logger, NoChallenge);

            return PasskeyAssertionVerification.Refused(challengeHash: null);
        }

        PasskeyAssertionResult<Account> assertion;

        try
        {
            assertion = await signInManager.PerformPasskeyAssertionAsync(credential).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            LogRefused(logger, NoCeremony);

            return PasskeyAssertionVerification.Refused(challengeHash);
        }

        if (!assertion.Succeeded || assertion.User is null || assertion.Passkey is null)
        {
            LogRefused(logger, AssertionRejected);

            return PasskeyAssertionVerification.Refused(challengeHash);
        }

        return new PasskeyAssertionVerification(challengeHash, assertion);
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Passkey assertion refused: {Reason}")]
    private static partial void LogRefused(ILogger logger, string reason);
}