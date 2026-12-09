namespace Aspiready.Core.Features.Organizations.Members.GetMember;

public sealed record GetMemberQuery(Guid AccountId, Guid OrganizationId, Guid MemberAccountId);