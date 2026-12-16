using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Notes.Notifications.SendNoteDeletedEmail;
using Aspiready.Core.Features.Organizations.Activity;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Notes.Writing.DeleteNote;

public static class DeleteNoteHandler
{
    public static async Task<(NoteResult, SendNoteDeletedEmailCommand?)> HandleAsync(DeleteNoteCommand command, OrganizationDbContext organization, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(organization);
        ArgumentNullException.ThrowIfNull(timeProvider);

        await NoteRowLock.AcquireAsync(organization, command.NoteId, cancellationToken).ConfigureAwait(false);

        Note? note = await organization.Notes.SingleOrDefaultAsync(candidate => candidate.Id == command.NoteId, cancellationToken).ConfigureAwait(false);

        if (note is null)
        {
            return (NoteResult.NotFound, null);
        }

        if (note.AuthorAccountId != command.Actor.AccountId && !command.Actor.IsAdministrator)
        {
            return (NoteResult.Forbidden, null);
        }

        DateTimeOffset now = timeProvider.GetStorableUtcNow();

        _ = organization.Notes.Remove(note);
        _ = organization.OrganizationActivities.Add(new OrganizationActivity
        {
            Id = Guid.CreateVersion7(now),
            OccurredAt = now,
            ActorAccountId = command.Actor.AccountId,
            Action = NoteActivityActions.Deleted,
            SubjectId = note.Id,
        });

        _ = await organization.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        SendNoteDeletedEmailCommand? notice = note.AuthorAccountId == command.Actor.AccountId
            ? null
            : new SendNoteDeletedEmailCommand(note.AuthorAccountId, command.Actor.OrganizationId, now);

        return (NoteResult.Removed, notice);
    }
}