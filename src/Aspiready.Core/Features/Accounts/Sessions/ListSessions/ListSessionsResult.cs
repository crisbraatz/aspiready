namespace Aspiready.Core.Features.Accounts.Sessions.ListSessions;

public sealed record ListSessionsResult(IReadOnlyList<DeviceSessionSummary> Sessions);