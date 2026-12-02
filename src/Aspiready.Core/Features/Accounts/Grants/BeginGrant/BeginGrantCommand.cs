namespace Aspiready.Core.Features.Accounts.Grants.BeginGrant;

public sealed record BeginGrantCommand(Guid AccountId, string Action, string? ResourceId, string ChallengeHash);