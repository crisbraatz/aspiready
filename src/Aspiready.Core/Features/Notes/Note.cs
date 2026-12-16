namespace Aspiready.Core.Features.Notes;

public sealed class Note
{
    public Guid Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;

    public Guid AuthorAccountId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset EditedAt { get; set; }

    public uint Version { get; set; }
}