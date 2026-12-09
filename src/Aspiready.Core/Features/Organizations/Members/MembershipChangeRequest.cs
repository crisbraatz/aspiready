namespace Aspiready.Core.Features.Organizations.Members;

internal sealed record MembershipChangeRequest(
    MembershipChange Change,
    Guid AccountId,
    Guid OrganizationId,
    Guid MemberAccountId,
    uint? ExpectedVersion,
    MembershipRole? NewRole,
    string? ClientAddress);