namespace Aspiready.Core.Features.Accounts.Recovery.ConfirmRecoveryTotp;

public sealed record ConfirmRecoveryTotpResult(ConfirmRecoveryTotpOutcome Outcome, int AttemptsRemaining)
{
    public static ConfirmRecoveryTotpResult Confirmed { get; } = new(ConfirmRecoveryTotpOutcome.Confirmed, AttemptsRemaining: 0);

    public static ConfirmRecoveryTotpResult CodeMalformed { get; } = new(ConfirmRecoveryTotpOutcome.CodeMalformed, AttemptsRemaining: 0);

    public static ConfirmRecoveryTotpResult NotRequired { get; } = new(ConfirmRecoveryTotpOutcome.NotRequired, AttemptsRemaining: 0);

    public static ConfirmRecoveryTotpResult Invalid { get; } = new(ConfirmRecoveryTotpOutcome.Invalid, AttemptsRemaining: 0);

    public static ConfirmRecoveryTotpResult CodeInvalid(int attemptsRemaining)
    {
        return new ConfirmRecoveryTotpResult(ConfirmRecoveryTotpOutcome.CodeInvalid, attemptsRemaining);
    }
}