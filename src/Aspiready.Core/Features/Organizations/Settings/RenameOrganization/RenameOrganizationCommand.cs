namespace Aspiready.Core.Features.Organizations.Settings.RenameOrganization;

public sealed record RenameOrganizationCommand(Guid AccountId, Guid OrganizationId, string Name, uint? ExpectedVersion, string? ClientAddress);