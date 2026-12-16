namespace Aspiready.Core.Features.Notes;

public sealed record NotePage(IReadOnlyList<NoteSummary> Items, int Page, int Total);