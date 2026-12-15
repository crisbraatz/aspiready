namespace Aspiready.Core.Features.Organizations.Members;

public sealed record MemberDetail(
    Guid AccountId,
    string Name,
    string Email,
    MembershipRole Role,
    MembershipStatus Status,
    DateTimeOffset JoinedAt,
    bool IsSelf,
    uint Version,
    Guid? PhotoVersion);