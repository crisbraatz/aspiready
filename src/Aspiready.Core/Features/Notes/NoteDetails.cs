using Aspiready.Core.Features.Organizations.Activity;
using Aspiready.Core.Features.Organizations.People;
using Aspiready.Core.Features.Organizations.Workspace;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Notes;

internal static class NoteDetails
{
    public const int HistoryLimit = 20;

    public static async Task<NoteDetail> LoadAsync(OrganizationDbContext organization, OrganizationPeople people, OrganizationMember actor, Note note, CancellationToken cancellationToken)
    {
        IQueryable<OrganizationActivity> activities = organization.OrganizationActivities
            .AsNoTracking()
            .Where(activity => activity.SubjectId == note.Id);

        int historyTotal = await activities.CountAsync(cancellationToken).ConfigureAwait(false);

        OrganizationActivity[] recent = await activities
            .OrderByDescending(activity => activity.OccurredAt)
            .ThenByDescending(activity => activity.Id)
            .Take(HistoryLimit)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        Guid[] accountIds = [note.AuthorAccountId, .. recent.Select(activity => activity.ActorAccountId)];
        IReadOnlyDictionary<Guid, OrganizationPerson> peopleById = await people.ResolveAsync(actor.OrganizationId, accountIds, cancellationToken).ConfigureAwait(false);

        NoteHistoryEntry[] history = [.. recent.Select(activity => new NoteHistoryEntry(activity.Action, peopleById[activity.ActorAccountId], activity.OccurredAt))];
        bool isAuthor = note.AuthorAccountId == actor.AccountId;

        return new NoteDetail(note.Id, note.Title, note.Body, peopleById[note.AuthorAccountId], note.CreatedAt, note.EditedAt, note.Version, CanEdit: isAuthor, CanDelete: isAuthor || actor.IsAdministrator, history, historyTotal);
    }
}