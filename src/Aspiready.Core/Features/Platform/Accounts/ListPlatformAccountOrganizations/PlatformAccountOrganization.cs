using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Platform.Organizations;

namespace Aspiready.Core.Features.Platform.Accounts.ListPlatformAccountOrganizations;

public sealed record PlatformAccountOrganization(
    Guid OrganizationId,
    string? Name,
    Guid? LogoVersion,
    MembershipRole Role,
    MembershipStatus MembershipStatus,
    PlatformOrganizationStatus OrganizationStatus);