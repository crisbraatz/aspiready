namespace Aspiready.Core.Features.Accounts.RecoveryKey.RegenerateRecoveryKey;

public sealed record RegenerateRecoveryKeyResult(RegenerateRecoveryKeyOutcome Outcome, string? RecoveryKey)
{
    public static RegenerateRecoveryKeyResult GrantInvalid { get; } = new(RegenerateRecoveryKeyOutcome.GrantInvalid, RecoveryKey: null);
}