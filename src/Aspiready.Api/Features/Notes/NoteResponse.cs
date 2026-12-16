using Aspiready.Api.Features.Organizations.People;

namespace Aspiready.Api.Features.Notes;

/// <summary>
/// A note with its history.
/// </summary>
/// <param name="NoteId">The identifier of the note.</param>
/// <param name="Title">The title, 1 to 120 characters.</param>
/// <param name="Body">The plain text, up to 4000 characters. Line breaks are kept; it is never interpreted as markup.</param>
/// <param name="Author">The member who wrote the note.</param>
/// <param name="CreatedAt">When the note was created.</param>
/// <param name="EditedAt">When the note was last edited; equal to <c>createdAt</c> until the first edit.</param>
/// <param name="Version">The row version of the note; send it in the <c>If-Match</c> header when editing.</param>
/// <param name="CanEdit">Whether the signed-in account can edit the note (only its author).</param>
/// <param name="CanDelete">Whether the signed-in account can delete the note (its author or an administrator).</param>
/// <param name="History">The 20 most recent changes, newest first.</param>
/// <param name="HistoryTotal">How many changes the note has in total.</param>
internal sealed record NoteResponse(
    Guid NoteId,
    string Title,
    string Body,
    OrganizationPersonResponse Author,
    DateTimeOffset CreatedAt,
    DateTimeOffset EditedAt,
    uint Version,
    bool CanEdit,
    bool CanDelete,
    IReadOnlyList<NoteHistoryEntryResponse> History,
    int HistoryTotal);