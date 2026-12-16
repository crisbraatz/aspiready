using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Notes;

public static class NoteRowLock
{
    public static async Task AcquireAsync(OrganizationDbContext organization, Guid noteId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(organization);

        _ = await organization.Database
            .ExecuteSqlAsync($"""SELECT 1 FROM "Notes" WHERE "Id" = {noteId} FOR UPDATE""", cancellationToken)
            .ConfigureAwait(false);
    }
}