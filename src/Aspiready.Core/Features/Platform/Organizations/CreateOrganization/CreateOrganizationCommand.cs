namespace Aspiready.Core.Features.Platform.Organizations.CreateOrganization;

public sealed record CreateOrganizationCommand(Guid AccountId, string Name, string ResponsibleEmail, string Language, string? ClientAddress);