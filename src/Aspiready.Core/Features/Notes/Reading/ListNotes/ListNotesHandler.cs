using Aspiready.Core.Common.Paging;
using Aspiready.Core.Features.Organizations.People;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Notes.Reading.ListNotes;

public static class ListNotesHandler
{
    private const string LikeEscape = "\\";

    public static async Task<NotePage> HandleAsync(ListNotesQuery query, OrganizationDbContext organization, OrganizationPeople people, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(organization);
        ArgumentNullException.ThrowIfNull(people);

        IQueryable<Note> notes = Filter(organization.Notes.AsNoTracking(), NoteText.CleanSearch(query.Search));
        int total = await notes.CountAsync(cancellationToken).ConfigureAwait(false);
        int page = ListPaging.ClampToLastPage(query.Page, total);

        var rows = await notes
            .OrderByDescending(note => note.EditedAt)
            .ThenByDescending(note => note.Id)
            .Skip((page - 1) * ListPaging.PageSize)
            .Take(ListPaging.PageSize)
            .Select(note => new { note.Id, note.Title, note.Body, note.AuthorAccountId, note.EditedAt })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyDictionary<Guid, OrganizationPerson> authors = await people
            .ResolveAsync(query.Actor.OrganizationId, [.. rows.Select(row => row.AuthorAccountId)], cancellationToken)
            .ConfigureAwait(false);

        NoteSummary[] items = [.. rows.Select(row => new NoteSummary(row.Id, row.Title, NoteText.Excerpt(row.Body), authors[row.AuthorAccountId], row.EditedAt))];

        return new NotePage(items, page, total);
    }

    private static IQueryable<Note> Filter(IQueryable<Note> notes, string term)
    {
        if (term.Length == 0)
        {
            return notes;
        }

        string pattern = $"%{EscapeLike(term)}%";

        return notes.Where(note => EF.Functions.ILike(note.Title, pattern, LikeEscape));
    }

    private static string EscapeLike(string term)
    {
        return term
            .Replace(LikeEscape, LikeEscape + LikeEscape, StringComparison.Ordinal)
            .Replace("%", LikeEscape + "%", StringComparison.Ordinal)
            .Replace("_", LikeEscape + "_", StringComparison.Ordinal);
    }
}