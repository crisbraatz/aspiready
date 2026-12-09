namespace Aspiready.Core.Features.Organizations.Members.ChangeMemberRole;

public sealed record ChangeMemberRoleCommand(Guid AccountId, Guid OrganizationId, Guid MemberAccountId, MembershipRole Role, uint? ExpectedVersion, string? ClientAddress);