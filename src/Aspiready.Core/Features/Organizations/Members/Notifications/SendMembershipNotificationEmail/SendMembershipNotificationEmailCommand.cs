namespace Aspiready.Core.Features.Organizations.Members.Notifications.SendMembershipNotificationEmail;

public sealed record SendMembershipNotificationEmailCommand(Guid AccountId, Guid OrganizationId, MembershipNotificationKind Kind, MembershipRole Role, DateTimeOffset OccurredAt);