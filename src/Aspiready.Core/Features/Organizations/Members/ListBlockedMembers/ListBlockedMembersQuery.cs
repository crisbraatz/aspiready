namespace Aspiready.Core.Features.Organizations.Members.ListBlockedMembers;

public sealed record ListBlockedMembersQuery(Guid AccountId, Guid OrganizationId, int Page);