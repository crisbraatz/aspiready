namespace Aspiready.Core.Features.Organizations.Members.ListMembers;

public sealed record ListMembersQuery(Guid AccountId, Guid OrganizationId, int Page);