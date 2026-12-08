namespace Aspiready.Core.Features.Platform.Organizations.CreateOrganization;

public sealed record CreateOrganizationResult(CreateOrganizationOutcome Outcome, Guid? OrganizationId);