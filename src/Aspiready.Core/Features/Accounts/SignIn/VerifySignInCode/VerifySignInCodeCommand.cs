namespace Aspiready.Core.Features.Accounts.SignIn.VerifySignInCode;

public sealed record VerifySignInCodeCommand(
    Guid ChallengeId,
    Guid AccountId,
    string? Code,
    string? ClientAddress,
    string? UserAgent,
    string? PreviousSessionTokenHash);