using FluentValidation;

namespace Aspiready.Core.Features.Notes.Writing.CreateNote;

public sealed class CreateNoteValidator : AbstractValidator<CreateNoteCommand>
{
    public CreateNoteValidator()
    {
        _ = RuleFor(command => command.Title).MustBeNoteTitle();
        _ = RuleFor(command => command.Body).MustBeNoteBody();
    }
}