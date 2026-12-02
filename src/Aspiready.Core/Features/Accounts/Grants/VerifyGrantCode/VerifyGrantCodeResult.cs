namespace Aspiready.Core.Features.Accounts.Grants.VerifyGrantCode;

public sealed record VerifyGrantCodeResult(VerifyGrantCodeOutcome Outcome, int AttemptsRemaining)
{
    public static VerifyGrantCodeResult Granted { get; } = new(VerifyGrantCodeOutcome.Granted, AttemptsRemaining: 0);

    public static VerifyGrantCodeResult CodeMalformed { get; } = new(VerifyGrantCodeOutcome.CodeMalformed, AttemptsRemaining: 0);

    public static VerifyGrantCodeResult Invalid { get; } = new(VerifyGrantCodeOutcome.Invalid, AttemptsRemaining: 0);

    public static VerifyGrantCodeResult CodeInvalid(int attemptsRemaining)
    {
        return new VerifyGrantCodeResult(VerifyGrantCodeOutcome.CodeInvalid, attemptsRemaining);
    }
}