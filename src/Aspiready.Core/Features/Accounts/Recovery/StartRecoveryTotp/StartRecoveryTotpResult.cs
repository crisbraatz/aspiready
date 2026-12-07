namespace Aspiready.Core.Features.Accounts.Recovery.StartRecoveryTotp;

public sealed record StartRecoveryTotpResult(StartRecoveryTotpOutcome Outcome, string? QrCode, string? ManualKey, string? Issuer, string? AccountLabel)
{
    public static StartRecoveryTotpResult Invalid { get; } = new(StartRecoveryTotpOutcome.Invalid, QrCode: null, ManualKey: null, Issuer: null, AccountLabel: null);

    public static StartRecoveryTotpResult NotRequired { get; } = new(StartRecoveryTotpOutcome.NotRequired, QrCode: null, ManualKey: null, Issuer: null, AccountLabel: null);
}