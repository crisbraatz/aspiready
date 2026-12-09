namespace Aspiready.Core.Features.Organizations;

public sealed class Membership
{
    public Guid AccountId { get; set; }

    public Guid OrganizationId { get; set; }

    public MembershipRole Role { get; set; }

    public MembershipStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset JoinedAt { get; set; }

    public DateTimeOffset? BlockedAt { get; set; }

    public DateTimeOffset? RemovedAt { get; set; }

    public uint Version { get; set; }
}