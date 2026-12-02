namespace Aspiready.Core.Features.Accounts.Sessions.EndOtherSessions;

public sealed record EndOtherSessionsCommand(Guid AccountId, Guid CurrentSessionId, string? ClientAddress);