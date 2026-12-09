namespace Aspiready.Core.Features.Platform.Organizations.Notifications.SendOrganizationStatusNotificationEmail;

public sealed record OrganizationStatusNotificationRecipient(Guid AccountId, string Address, string Name, string Language, string OrganizationName);