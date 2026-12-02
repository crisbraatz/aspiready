namespace Aspiready.Core.Features.Accounts.RecoveryKey.AcknowledgeRecoveryKey;

public sealed record AcknowledgeRecoveryKeyCommand(Guid AccountId, string? ClientAddress);