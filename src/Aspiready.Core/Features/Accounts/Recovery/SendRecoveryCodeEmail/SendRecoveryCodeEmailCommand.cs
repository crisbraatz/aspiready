namespace Aspiready.Core.Features.Accounts.Recovery.SendRecoveryCodeEmail;

public sealed record SendRecoveryCodeEmailCommand(Guid RecoveryId, DateTimeOffset RequestedAt);