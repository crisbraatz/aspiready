namespace Aspiready.Core.Features.Accounts.Recovery.CheckRecoveryResend;

public sealed record CheckRecoveryResendQuery(Guid RecoveryId, Guid StateVersion);