using Aspiready.Api.Features.Organizations.People;

namespace Aspiready.Api.Features.Notes;

/// <summary>
/// One change in the history of a note.
/// </summary>
/// <param name="Action">What happened, either <c>created</c> or <c>edited</c>.</param>
/// <param name="Actor">Who made the change.</param>
/// <param name="OccurredAt">When the change happened.</param>
internal sealed record NoteHistoryEntryResponse(string Action, OrganizationPersonResponse Actor, DateTimeOffset OccurredAt);