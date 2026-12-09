namespace Aspiready.Core.Features.Organizations.Members.BlockMember;

public sealed record BlockMemberCommand(Guid AccountId, Guid OrganizationId, Guid MemberAccountId, uint? ExpectedVersion, string? ClientAddress);