namespace Aspiready.Core.Features.Accounts.Recovery.StartRecoveryTotp;

public sealed record StartRecoveryTotpCommand(Guid RecoveryId, Guid StateVersion);