namespace Aspiready.Core.Features.Platform.Organizations.ListPlatformOrganizationInvitations;

public sealed record ListPlatformOrganizationInvitationsQuery(Guid AccountId, Guid OrganizationId, int Page);