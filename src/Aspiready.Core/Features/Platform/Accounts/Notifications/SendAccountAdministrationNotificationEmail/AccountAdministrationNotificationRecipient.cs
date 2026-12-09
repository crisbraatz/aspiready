namespace Aspiready.Core.Features.Platform.Accounts.Notifications.SendAccountAdministrationNotificationEmail;

public sealed record AccountAdministrationNotificationRecipient(Guid AccountId, string Address, string Name, string Language);