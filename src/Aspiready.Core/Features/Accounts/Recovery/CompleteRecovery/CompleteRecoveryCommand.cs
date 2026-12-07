namespace Aspiready.Core.Features.Accounts.Recovery.CompleteRecovery;

public sealed record CompleteRecoveryCommand(Guid RecoveryId, Guid StateVersion, string? ClientAddress, string? UserAgent, string? PreviousSessionTokenHash);