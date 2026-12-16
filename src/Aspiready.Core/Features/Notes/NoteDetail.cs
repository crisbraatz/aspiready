using Aspiready.Core.Features.Organizations.People;

namespace Aspiready.Core.Features.Notes;

public sealed record NoteDetail(
    Guid Id,
    string Title,
    string Body,
    OrganizationPerson Author,
    DateTimeOffset CreatedAt,
    DateTimeOffset EditedAt,
    uint Version,
    bool CanEdit,
    bool CanDelete,
    IReadOnlyList<NoteHistoryEntry> History,
    int HistoryTotal);