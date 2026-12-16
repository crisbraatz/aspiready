using FluentValidation;

namespace Aspiready.Core.Features.Notes.Reading.ListNotes;

public sealed class ListNotesValidator : AbstractValidator<ListNotesQuery>
{
    public ListNotesValidator()
    {
        _ = RuleFor(query => query.Search).MustBeNoteSearch();
    }
}