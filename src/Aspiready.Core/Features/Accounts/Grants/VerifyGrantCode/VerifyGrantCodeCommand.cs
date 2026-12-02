namespace Aspiready.Core.Features.Accounts.Grants.VerifyGrantCode;

public sealed record VerifyGrantCodeCommand(Guid AccountId, Guid GrantId, string? Code, string? ClientAddress);