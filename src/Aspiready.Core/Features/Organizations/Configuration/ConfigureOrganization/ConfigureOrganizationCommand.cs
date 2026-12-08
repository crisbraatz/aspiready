namespace Aspiready.Core.Features.Organizations.Configuration.ConfigureOrganization;

public sealed record ConfigureOrganizationCommand(Guid AccountId, Guid OrganizationId, string Name, string? ClientAddress);