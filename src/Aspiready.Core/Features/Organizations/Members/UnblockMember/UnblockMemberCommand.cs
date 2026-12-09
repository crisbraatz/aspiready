namespace Aspiready.Core.Features.Organizations.Members.UnblockMember;

public sealed record UnblockMemberCommand(Guid AccountId, Guid OrganizationId, Guid MemberAccountId, uint? ExpectedVersion, string? ClientAddress);