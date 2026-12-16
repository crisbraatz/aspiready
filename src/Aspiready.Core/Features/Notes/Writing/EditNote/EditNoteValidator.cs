using FluentValidation;

namespace Aspiready.Core.Features.Notes.Writing.EditNote;

public sealed class EditNoteValidator : AbstractValidator<EditNoteCommand>
{
    public EditNoteValidator()
    {
        _ = RuleFor(command => command.Title).MustBeNoteTitle();
        _ = RuleFor(command => command.Body).MustBeNoteBody();
    }
}