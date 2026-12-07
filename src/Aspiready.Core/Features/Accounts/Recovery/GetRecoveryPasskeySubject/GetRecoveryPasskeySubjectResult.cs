namespace Aspiready.Core.Features.Accounts.Recovery.GetRecoveryPasskeySubject;

public sealed record GetRecoveryPasskeySubjectResult(GetRecoveryPasskeySubjectOutcome Outcome, Guid AccountId, string Email, string Name)
{
    public static GetRecoveryPasskeySubjectResult NotFound { get; } = new(GetRecoveryPasskeySubjectOutcome.NotFound, Guid.Empty, string.Empty, string.Empty);
}