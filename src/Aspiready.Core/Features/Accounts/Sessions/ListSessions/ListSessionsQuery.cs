namespace Aspiready.Core.Features.Accounts.Sessions.ListSessions;

public sealed record ListSessionsQuery(Guid AccountId, Guid CurrentSessionId);