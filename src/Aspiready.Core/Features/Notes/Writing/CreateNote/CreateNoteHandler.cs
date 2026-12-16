using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Organizations.Activity;
using Aspiready.Core.Features.Organizations.People;
using Aspiready.Core.Infrastructure.Persistence;

namespace Aspiready.Core.Features.Notes.Writing.CreateNote;

public static class CreateNoteHandler
{
    public static async Task<NoteDetail> HandleAsync(
        CreateNoteCommand command,
        OrganizationDbContext organization,
        TimeProvider timeProvider,
        OrganizationPeople people,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(organization);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(people);

        IReadOnlyDictionary<Guid, OrganizationPerson> peopleById = await people.ResolveAsync(command.Actor.OrganizationId, [command.Actor.AccountId], cancellationToken).ConfigureAwait(false);
        DateTimeOffset now = timeProvider.GetStorableUtcNow();

        Note note = new()
        {
            Id = Guid.CreateVersion7(now),
            Title = NoteText.CleanTitle(command.Title),
            Body = NoteText.CleanBody(command.Body),
            AuthorAccountId = command.Actor.AccountId,
            CreatedAt = now,
            EditedAt = now,
        };

        _ = organization.Notes.Add(note);
        _ = organization.OrganizationActivities.Add(new OrganizationActivity
        {
            Id = Guid.CreateVersion7(now),
            OccurredAt = now,
            ActorAccountId = command.Actor.AccountId,
            Action = NoteActivityActions.Created,
            SubjectId = note.Id,
        });

        _ = await organization.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        OrganizationPerson author = peopleById[command.Actor.AccountId];

        return new NoteDetail(note.Id, note.Title, note.Body, author, note.CreatedAt, note.EditedAt, note.Version, CanEdit: true, CanDelete: true, [new NoteHistoryEntry(NoteActivityActions.Created, author, now)], HistoryTotal: 1);
    }
}