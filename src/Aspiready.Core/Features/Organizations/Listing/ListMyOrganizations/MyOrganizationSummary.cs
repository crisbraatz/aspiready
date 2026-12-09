namespace Aspiready.Core.Features.Organizations.Listing.ListMyOrganizations;

public sealed record MyOrganizationSummary(Guid OrganizationId, string? Name, OrganizationStatus Status, Guid? LogoVersion, bool Ready, MembershipRole Role);