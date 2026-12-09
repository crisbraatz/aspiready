using Aspiready.Api.Features.Platform.Organizations.GetPlatformOrganization;
using Aspiready.Core.Features.Platform.Organizations.GetPlatformOrganization;

namespace Aspiready.Api.Features.Platform.Organizations;

internal static class PlatformOrganizationDetailResponses
{
    public static PlatformOrganizationDetailResponse ToResponse(PlatformOrganizationDetail detail)
    {
        ArgumentNullException.ThrowIfNull(detail);

        return new PlatformOrganizationDetailResponse(
            detail.OrganizationId,
            detail.Name,
            PlatformOrganizationStatusTexts.ToText(detail.Status),
            detail.ResponsibleEmail,
            detail.InvitationManageable,
            detail.DatabaseName,
            detail.LogoVersion,
            detail.CreatedAt,
            detail.Version);
    }
}