namespace Aspiready.Core.Features.Accounts.Sessions;

public sealed record AuthenticatedSession(Guid SessionId, Guid AccountId);