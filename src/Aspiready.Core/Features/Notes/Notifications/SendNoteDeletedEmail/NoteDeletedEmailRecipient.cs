namespace Aspiready.Core.Features.Notes.Notifications.SendNoteDeletedEmail;

public sealed record NoteDeletedEmailRecipient(Guid AccountId, string Address, string Name, string Language, string OrganizationName);