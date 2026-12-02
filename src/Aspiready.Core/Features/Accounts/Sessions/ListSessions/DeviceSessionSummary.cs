namespace Aspiready.Core.Features.Accounts.Sessions.ListSessions;

public sealed record DeviceSessionSummary(Guid Id, string Browser, string OperatingSystem, DateTimeOffset CreatedAt, DateTimeOffset LastUsedAt, bool IsCurrent);