namespace Aspiready.Core.Features.Platform.Organizations;

internal sealed record OrganizationStatusChangeRequest(OrganizationStatusChange Change, Guid AccountId, Guid OrganizationId, uint? ExpectedVersion, string? ClientAddress);