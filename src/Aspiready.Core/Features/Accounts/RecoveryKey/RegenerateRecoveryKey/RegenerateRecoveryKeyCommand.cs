namespace Aspiready.Core.Features.Accounts.RecoveryKey.RegenerateRecoveryKey;

public sealed record RegenerateRecoveryKeyCommand(Guid AccountId, Guid GrantId, string? ClientAddress);