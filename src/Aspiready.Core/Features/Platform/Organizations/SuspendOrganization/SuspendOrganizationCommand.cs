namespace Aspiready.Core.Features.Platform.Organizations.SuspendOrganization;

public sealed record SuspendOrganizationCommand(Guid AccountId, Guid OrganizationId, uint? ExpectedVersion, string? ClientAddress);