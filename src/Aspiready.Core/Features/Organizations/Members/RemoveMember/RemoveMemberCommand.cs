namespace Aspiready.Core.Features.Organizations.Members.RemoveMember;

public sealed record RemoveMemberCommand(Guid AccountId, Guid OrganizationId, Guid MemberAccountId, uint? ExpectedVersion, string? ClientAddress);