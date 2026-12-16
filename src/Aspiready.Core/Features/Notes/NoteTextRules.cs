using FluentValidation;

namespace Aspiready.Core.Features.Notes;

public static class NoteTextRules
{
    public const string TitleRequiredCode = "note.title.required";

    public const string TitleTooLongCode = "note.title.tooLong";

    public const string TitleInvalidCode = "note.title.invalid";

    public const string BodyTooLongCode = "note.body.tooLong";

    public const string BodyInvalidCode = "note.body.invalid";

    public const string SearchTooLongCode = "note.search.tooLong";

    public static IRuleBuilderOptions<TTarget, string> MustBeNoteTitle<TTarget>(this IRuleBuilderInitial<TTarget, string> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule
            .Cascade(CascadeMode.Stop)
            .Must(title => NoteText.CleanTitle(title).Length > 0)
            .WithErrorCode(TitleRequiredCode)
            .Must(title => NoteText.CleanTitle(title).Length <= NoteConfiguration.TitleMaxLength)
            .WithErrorCode(TitleTooLongCode)
            .Must(title => !NoteText.HasForbiddenCharacter(NoteText.CleanTitle(title), allowLineBreaks: false))
            .WithErrorCode(TitleInvalidCode);
    }

    public static IRuleBuilderOptions<TTarget, string> MustBeNoteBody<TTarget>(this IRuleBuilderInitial<TTarget, string> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule
            .Cascade(CascadeMode.Stop)
            .Must(body => NoteText.CleanBody(body).Length <= NoteConfiguration.BodyMaxLength)
            .WithErrorCode(BodyTooLongCode)
            .Must(body => !NoteText.HasForbiddenCharacter(NoteText.CleanBody(body), allowLineBreaks: true))
            .WithErrorCode(BodyInvalidCode);
    }

    public static IRuleBuilderOptions<TTarget, string> MustBeNoteSearch<TTarget>(this IRuleBuilderInitial<TTarget, string> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule
            .Must(search => NoteText.CleanSearch(search).Length <= NoteConfiguration.TitleMaxLength)
            .WithErrorCode(SearchTooLongCode);
    }
}