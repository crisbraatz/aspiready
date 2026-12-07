namespace Aspiready.Core.Features.Accounts.Recovery.StartRecovery;

public sealed record StartRecoveryResult(Guid RecoveryId, Guid StateVersion, DateTimeOffset ResendAvailableAt, DateTimeOffset ExpiresAt);