using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

namespace Aspiready.Tests.Support;

internal static class OrganizationMembershipSeed
{
    public static async Task<SeededAccount> SignedInAsync(IntegrationFixture fixture, ApiFactory api, string email, Guid? organizationId, MembershipRole role = MembershipRole.Administrator, bool platformAdministrator = false)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(api);

        SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, email, platformAdministrator).ConfigureAwait(false);

        if (organizationId is null)
        {
            return account;
        }

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.Memberships.Add(new Membership
            {
                AccountId = account.AccountId,
                OrganizationId = organizationId.Value,
                Role = role,
                Status = MembershipStatus.Active,
                CreatedAt = fixture.Time.GetUtcNow(),
            });
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }

        return account;
    }
}