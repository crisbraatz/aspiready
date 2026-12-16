namespace Aspiready.Api.Features.Notes;

/// <summary>
/// One page of notes, the most recently edited first.
/// </summary>
/// <param name="Items">The notes of the page.</param>
/// <param name="Page">The page number, starting at 1.</param>
/// <param name="PageSize">The number of notes per page.</param>
/// <param name="Total">The number of notes that match.</param>
internal sealed record NotesResponse(IReadOnlyList<NoteSummaryResponse> Items, int Page, int PageSize, int Total);