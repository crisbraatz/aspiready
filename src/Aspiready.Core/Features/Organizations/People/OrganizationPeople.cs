using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace Aspiready.Core.Features.Organizations.People;

public sealed class OrganizationPeople(NpgsqlDataSource dataSource)
{
    public async Task<IReadOnlyDictionary<Guid, OrganizationPerson>> ResolveAsync(Guid organizationId, IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(accountIds);

        Guid[] requested = [.. accountIds.Distinct()];
        Dictionary<Guid, OrganizationPerson> people = requested.ToDictionary(accountId => accountId, _ => OrganizationPerson.Former);

        if (requested.Length == 0)
        {
            return people;
        }

        PlatformDbContext platform = new(PlatformDbContextOptions.Create(dataSource));
        await using (platform.ConfigureAwait(false))
        {
            var rows = await platform.Users
                .AsNoTracking()
                .Where(account => requested.Contains(account.Id))
                .Select(account => new
                {
                    account.Id,
                    account.Name,
                    account.Status,
                    account.PhotoObjectId,
                    IsActiveMember = platform.Memberships.Any(membership => membership.AccountId == account.Id && membership.OrganizationId == organizationId && membership.Status == MembershipStatus.Active),
                })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            foreach (var row in rows)
            {
                people[row.Id] = Describe(row.Id, row.Name, row.Status, row.PhotoObjectId, row.IsActiveMember);
            }
        }

        return people;
    }

    private static OrganizationPerson Describe(Guid accountId, string name, AccountStatus status, Guid? photoVersion, bool isActiveMember)
    {
        return (status, isActiveMember) switch
        {
            (AccountStatus.Deleted, _) => OrganizationPerson.Deleted,
            (_, true) => new OrganizationPerson(OrganizationPersonState.Active, accountId, name, photoVersion),
            _ => OrganizationPerson.Former,
        };
    }
}