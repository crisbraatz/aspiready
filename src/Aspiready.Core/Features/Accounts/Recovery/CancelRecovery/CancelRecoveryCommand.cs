namespace Aspiready.Core.Features.Accounts.Recovery.CancelRecovery;

public sealed record CancelRecoveryCommand(Guid RecoveryId, Guid StateVersion);