using Aspiready.Core.Features.Organizations.People;

namespace Aspiready.Core.Features.Notes;

public sealed record NoteHistoryEntry(string Action, OrganizationPerson Actor, DateTimeOffset OccurredAt);