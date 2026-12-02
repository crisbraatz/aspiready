namespace Aspiready.Core.Features.Accounts.SignIn.SignInWithPasskey;

public sealed record SignInWithPasskeyResult(
    SignInWithPasskeyOutcome Outcome,
    Guid? AccountId,
    Guid? SessionId,
    string? SessionToken,
    Guid? ChallengeId,
    DateTimeOffset? ChallengeExpiresAt)
{
    public static SignInWithPasskeyResult Failed { get; } = new(SignInWithPasskeyOutcome.Failed, AccountId: null, SessionId: null, SessionToken: null, ChallengeId: null, ChallengeExpiresAt: null);
}