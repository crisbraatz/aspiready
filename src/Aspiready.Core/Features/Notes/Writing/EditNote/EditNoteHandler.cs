using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Organizations.Activity;
using Aspiready.Core.Features.Organizations.People;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Notes.Writing.EditNote;

public static class EditNoteHandler
{
    public static async Task<NoteResult> HandleAsync(
        EditNoteCommand command,
        OrganizationDbContext organization,
        TimeProvider timeProvider,
        OrganizationPeople people,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(organization);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(people);

        await NoteRowLock.AcquireAsync(organization, command.NoteId, cancellationToken).ConfigureAwait(false);

        Note? note = await organization.Notes.SingleOrDefaultAsync(candidate => candidate.Id == command.NoteId, cancellationToken).ConfigureAwait(false);

        if (note is null)
        {
            return NoteResult.NotFound;
        }

        if (note.AuthorAccountId != command.Actor.AccountId)
        {
            return NoteResult.Forbidden;
        }

        if (command.ExpectedVersion != note.Version)
        {
            return NoteResult.VersionMismatch;
        }

        string title = NoteText.CleanTitle(command.Title);
        string body = NoteText.CleanBody(command.Body);

        if (!string.Equals(title, note.Title, StringComparison.Ordinal) || !string.Equals(body, note.Body, StringComparison.Ordinal))
        {
            DateTimeOffset now = timeProvider.GetStorableUtcNow();

            note.Title = title;
            note.Body = body;
            note.EditedAt = now;

            _ = organization.OrganizationActivities.Add(new OrganizationActivity
            {
                Id = Guid.CreateVersion7(now),
                OccurredAt = now,
                ActorAccountId = command.Actor.AccountId,
                Action = NoteActivityActions.Edited,
                SubjectId = note.Id,
            });

            _ = await organization.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return NoteResult.Succeeded(await NoteDetails.LoadAsync(organization, people, command.Actor, note, cancellationToken).ConfigureAwait(false));
    }
}