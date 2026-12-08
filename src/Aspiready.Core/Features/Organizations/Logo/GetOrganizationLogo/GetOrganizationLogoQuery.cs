namespace Aspiready.Core.Features.Organizations.Logo.GetOrganizationLogo;

public sealed record GetOrganizationLogoQuery(Guid AccountId, Guid OrganizationId, Guid? LogoVersion);