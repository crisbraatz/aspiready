namespace Aspiready.Core.Features.Accounts.Recovery.GetRecovery;

public sealed record GetRecoveryQuery(Guid RecoveryId, Guid StateVersion);