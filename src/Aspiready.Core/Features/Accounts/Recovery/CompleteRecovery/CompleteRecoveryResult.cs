namespace Aspiready.Core.Features.Accounts.Recovery.CompleteRecovery;

public sealed record CompleteRecoveryResult(CompleteRecoveryOutcome Outcome, Guid? AccountId, string? RecoveryKey, Guid? SessionId, string? SessionToken)
{
    public static CompleteRecoveryResult Invalid { get; } = new(CompleteRecoveryOutcome.Invalid, AccountId: null, RecoveryKey: null, SessionId: null, SessionToken: null);

    public static CompleteRecoveryResult Incomplete { get; } = new(CompleteRecoveryOutcome.Incomplete, AccountId: null, RecoveryKey: null, SessionId: null, SessionToken: null);
}