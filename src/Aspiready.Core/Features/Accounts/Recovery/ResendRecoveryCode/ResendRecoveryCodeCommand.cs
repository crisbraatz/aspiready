namespace Aspiready.Core.Features.Accounts.Recovery.ResendRecoveryCode;

public sealed record ResendRecoveryCodeCommand(Guid RecoveryId, Guid StateVersion, bool CodeDeliveryAllowed);