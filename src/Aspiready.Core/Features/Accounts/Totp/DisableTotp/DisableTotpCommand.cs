namespace Aspiready.Core.Features.Accounts.Totp.DisableTotp;

public sealed record DisableTotpCommand(Guid AccountId, Guid GrantId, string? ClientAddress);