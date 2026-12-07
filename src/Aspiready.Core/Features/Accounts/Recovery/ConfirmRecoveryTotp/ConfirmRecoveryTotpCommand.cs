namespace Aspiready.Core.Features.Accounts.Recovery.ConfirmRecoveryTotp;

public sealed record ConfirmRecoveryTotpCommand(Guid RecoveryId, Guid StateVersion, string? Code);