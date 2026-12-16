namespace Aspiready.Core.Features.Notes.Notifications.SendNoteDeletedEmail;

public sealed record SendNoteDeletedEmailCommand(Guid AuthorAccountId, Guid OrganizationId, DateTimeOffset OccurredAt);