namespace Aspiready.Core.Features.Organizations.Logo.UploadOrganizationLogo;

public sealed record UploadOrganizationLogoCommand(Guid AccountId, Guid OrganizationId, uint? ExpectedVersion, Stream Content, string? ClientAddress);