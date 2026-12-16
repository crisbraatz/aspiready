using Aspiready.Api.Features.Organizations.People;
using Aspiready.Core.Common.Paging;
using Aspiready.Core.Features.Notes;

namespace Aspiready.Api.Features.Notes;

internal static class NoteResponses
{
    public static NoteResponse ToResponse(NoteDetail note)
    {
        ArgumentNullException.ThrowIfNull(note);

        NoteHistoryEntryResponse[] history = [.. note.History.Select(entry => new NoteHistoryEntryResponse(ToText(entry.Action), OrganizationPersonResponses.ToResponse(entry.Actor), entry.OccurredAt))];

        return new NoteResponse(note.Id, note.Title, note.Body, OrganizationPersonResponses.ToResponse(note.Author), note.CreatedAt, note.EditedAt, note.Version, note.CanEdit, note.CanDelete, history, note.HistoryTotal);
    }

    public static NotesResponse ToResponse(NotePage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        NoteSummaryResponse[] items = [.. page.Items.Select(note => new NoteSummaryResponse(note.Id, note.Title, note.Excerpt, OrganizationPersonResponses.ToResponse(note.Author), note.EditedAt))];

        return new NotesResponse(items, page.Page, ListPaging.PageSize, page.Total);
    }

    private static string ToText(string action)
    {
        return action switch
        {
            NoteActivityActions.Created => "created",
            NoteActivityActions.Edited => "edited",
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Unknown note activity action."),
        };
    }
}