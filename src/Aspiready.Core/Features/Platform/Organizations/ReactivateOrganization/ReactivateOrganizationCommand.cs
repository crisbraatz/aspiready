namespace Aspiready.Core.Features.Platform.Organizations.ReactivateOrganization;

public sealed record ReactivateOrganizationCommand(Guid AccountId, Guid OrganizationId, uint? ExpectedVersion, string? ClientAddress);