namespace Aspiready.Core.Features.Organizations.Logo.UploadOrganizationLogo;

public sealed record UploadOrganizationLogoCommand(Guid AccountId, Guid OrganizationId, uint? ExpectedVersion, ReadOnlyMemory<byte> Content, string? ClientAddress);