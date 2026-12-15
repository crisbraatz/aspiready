namespace Aspiready.Api.Features.Platform.Accounts;

/// <summary>
/// An account as the platform administrators see it in the detail.
/// </summary>
/// <param name="AccountId">The identifier of the account.</param>
/// <param name="Name">The account name.</param>
/// <param name="Email">The account e-mail address.</param>
/// <param name="Status">Either <c>active</c> or <c>blocked</c>.</param>
/// <param name="CreatedAt">When the account was created.</param>
/// <param name="LastAccessAt">When the account was last used to access the platform. Null when it never was.</param>
/// <param name="IsPlatformAdministrator">Whether the account is a platform administrator.</param>
/// <param name="ActiveSessionCount">The number of device sessions still inside the idle and absolute limits.</param>
/// <param name="IsSelf">Whether the account is the caller's own. Actions on one's own account are refused.</param>
/// <param name="Version">The version to send in the <c>If-Match</c> header of block, unblock, make and remove platform administrator.</param>
/// <param name="PhotoVersion">The version of the photo for <c>GET /api/accounts/{accountId}/photo?v=</c>. Null when the account has no photo.</param>
internal sealed record PlatformAccountDetailResponse(
    Guid AccountId,
    string Name,
    string Email,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastAccessAt,
    bool IsPlatformAdministrator,
    int ActiveSessionCount,
    bool IsSelf,
    int Version,
    Guid? PhotoVersion);