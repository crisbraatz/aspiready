namespace Aspiready.Core.Features.Accounts.Recovery.CompleteRecovery;

public sealed record CompleteRecoveryResult(CompleteRecoveryOutcome Outcome, Guid? AccountId, string? RecoveryKey, Guid? SessionId, string? SessionToken, string? Language, AccountAppearance? Appearance)
{
    public static CompleteRecoveryResult Invalid { get; } = new(CompleteRecoveryOutcome.Invalid, AccountId: null, RecoveryKey: null, SessionId: null, SessionToken: null, Language: null, Appearance: null);

    public static CompleteRecoveryResult Incomplete { get; } = new(CompleteRecoveryOutcome.Incomplete, AccountId: null, RecoveryKey: null, SessionId: null, SessionToken: null, Language: null, Appearance: null);
}