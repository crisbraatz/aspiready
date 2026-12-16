using Aspiready.Api.Features.Organizations.People;

namespace Aspiready.Api.Features.Notes;

/// <summary>
/// A note as the list shows it.
/// </summary>
/// <param name="NoteId">The identifier of the note.</param>
/// <param name="Title">The title.</param>
/// <param name="Excerpt">The first 160 characters of the text with whitespace collapsed, ending with an ellipsis when it was cut.</param>
/// <param name="Author">The member who wrote the note.</param>
/// <param name="EditedAt">When the note was last edited.</param>
internal sealed record NoteSummaryResponse(Guid NoteId, string Title, string Excerpt, OrganizationPersonResponse Author, DateTimeOffset EditedAt);