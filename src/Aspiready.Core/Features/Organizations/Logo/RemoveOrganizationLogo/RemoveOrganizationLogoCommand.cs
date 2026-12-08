namespace Aspiready.Core.Features.Organizations.Logo.RemoveOrganizationLogo;

public sealed record RemoveOrganizationLogoCommand(Guid AccountId, Guid OrganizationId, uint? ExpectedVersion, string? ClientAddress);