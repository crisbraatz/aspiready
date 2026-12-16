namespace Aspiready.Core.Features.Notes;

public sealed record NoteResult(NoteOutcome Outcome, NoteDetail? Note)
{
    public static NoteResult NotFound { get; } = new(NoteOutcome.NotFound, Note: null);

    public static NoteResult Forbidden { get; } = new(NoteOutcome.Forbidden, Note: null);

    public static NoteResult VersionMismatch { get; } = new(NoteOutcome.VersionMismatch, Note: null);

    public static NoteResult Removed { get; } = new(NoteOutcome.Succeeded, Note: null);

    public static NoteResult Succeeded(NoteDetail note)
    {
        ArgumentNullException.ThrowIfNull(note);

        return new NoteResult(NoteOutcome.Succeeded, note);
    }
}