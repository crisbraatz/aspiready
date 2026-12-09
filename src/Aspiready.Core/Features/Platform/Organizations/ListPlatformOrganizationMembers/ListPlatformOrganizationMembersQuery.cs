namespace Aspiready.Core.Features.Platform.Organizations.ListPlatformOrganizationMembers;

public sealed record ListPlatformOrganizationMembersQuery(Guid AccountId, Guid OrganizationId, int Page);