namespace Aspiready.Core.Features.Organizations.Members.Notifications.SendMembershipNotificationEmail;

public sealed record MembershipNotificationRecipient(Guid AccountId, string Address, string Name, string Language, string OrganizationName);