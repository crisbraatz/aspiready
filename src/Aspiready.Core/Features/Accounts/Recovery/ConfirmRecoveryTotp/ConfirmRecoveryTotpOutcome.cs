namespace Aspiready.Core.Features.Accounts.Recovery.ConfirmRecoveryTotp;

public enum ConfirmRecoveryTotpOutcome
{
    Confirmed,
    CodeInvalid,
    CodeMalformed,
    NotRequired,
    Invalid,
}