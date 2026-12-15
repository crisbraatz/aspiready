using Aspiready.Core.Features.Platform.Accounts;

namespace Aspiready.Api.Features.Platform.Accounts;

internal static class PlatformAccountDetailResponses
{
    public static PlatformAccountDetailResponse ToResponse(PlatformAccountDetail detail)
    {
        ArgumentNullException.ThrowIfNull(detail);

        return new PlatformAccountDetailResponse(
            detail.AccountId,
            detail.Name,
            detail.Email,
            AccountStatuses.ToText(detail.Status),
            detail.CreatedAt,
            detail.LastAccessAt,
            detail.IsPlatformAdministrator,
            detail.ActiveSessionCount,
            detail.IsSelf,
            detail.Version,
            detail.PhotoVersion);
    }
}