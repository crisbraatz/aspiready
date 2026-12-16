namespace Aspiready.Api.Features.Notes.Writing.EditNote;

/// <summary>
/// The new content of a note.
/// </summary>
/// <param name="Title">The title; whitespace around it is trimmed, 1 to 120 characters, without control characters.</param>
/// <param name="Body">The plain text, up to 4000 characters; line breaks and tabs are allowed. May be empty.</param>
internal sealed record EditNoteRequest(string? Title, string? Body);