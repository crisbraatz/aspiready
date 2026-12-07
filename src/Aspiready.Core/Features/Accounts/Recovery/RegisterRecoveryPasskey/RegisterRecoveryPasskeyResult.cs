namespace Aspiready.Core.Features.Accounts.Recovery.RegisterRecoveryPasskey;

public sealed record RegisterRecoveryPasskeyResult(RegisterRecoveryPasskeyOutcome Outcome)
{
    public static RegisterRecoveryPasskeyResult Registered { get; } = new(RegisterRecoveryPasskeyOutcome.Registered);

    public static RegisterRecoveryPasskeyResult PasskeyRefused { get; } = new(RegisterRecoveryPasskeyOutcome.PasskeyRefused);

    public static RegisterRecoveryPasskeyResult Invalid { get; } = new(RegisterRecoveryPasskeyOutcome.Invalid);
}