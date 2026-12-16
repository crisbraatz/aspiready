using Aspiready.Core.Features.Organizations.People;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Notes.Reading.GetNote;

public static class GetNoteHandler
{
    public static async Task<NoteResult> HandleAsync(GetNoteQuery query, OrganizationDbContext organization, OrganizationPeople people, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(organization);
        ArgumentNullException.ThrowIfNull(people);

        Note? note = await organization.Notes
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == query.NoteId, cancellationToken)
            .ConfigureAwait(false);

        return note is null
            ? NoteResult.NotFound
            : NoteResult.Succeeded(await NoteDetails.LoadAsync(organization, people, query.Actor, note, cancellationToken).ConfigureAwait(false));
    }
}