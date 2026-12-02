namespace Aspiready.Api.Features.Accounts.Sessions.ListSessions;

/// <summary>
/// One active session of the signed-in account.
/// </summary>
/// <param name="Id">The public id of the session. It is not the cookie value.</param>
/// <param name="Browser">The browser name derived from the User-Agent when the session was created.</param>
/// <param name="OperatingSystem">The operating system name derived from the User-Agent when the session was created.</param>
/// <param name="CreatedAt">When the session was created.</param>
/// <param name="LastUsedAt">When the session was last used, at a granularity of five minutes.</param>
/// <param name="IsCurrent"><c>true</c> for the session that made this request.</param>
internal sealed record DeviceSessionResponse(Guid Id, string Browser, string OperatingSystem, DateTimeOffset CreatedAt, DateTimeOffset LastUsedAt, bool IsCurrent);