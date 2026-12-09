using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

namespace Aspiready.Tests.Support;

internal static class OrganizationMembershipSeed
{
    public static async Task<SeededAccount> SignedInAsync(IntegrationFixture fixture, ApiFactory api, string email, Guid? organizationId, MembershipRole role = MembershipRole.Administrator, bool platformAdministrator = false, MembershipStatus status = MembershipStatus.Active, string name = "Totp Person")
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(api);

        SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, email, platformAdministrator, name).ConfigureAwait(false);

        if (organizationId is null)
        {
            return account;
        }

        await AddAsync(fixture, account.AccountId, organizationId.Value, role, status).ConfigureAwait(false);

        return account;
    }

    public static async Task<Guid> AddMemberAsync(IntegrationFixture fixture, ApiFactory api, string email, string name, Guid organizationId, MembershipRole role = MembershipRole.Member, MembershipStatus status = MembershipStatus.Active)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(api);

        await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(false);

        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services, email, name).ConfigureAwait(false);

        await AddAsync(fixture, accountId, organizationId, role, status).ConfigureAwait(false);

        return accountId;
    }

    public static async Task AddManyAsync(IntegrationFixture fixture, Guid organizationId, int count, string namePrefix)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        DateTimeOffset now = fixture.Time.GetStorableUtcNow();

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            for (int index = 0; index < count; index++)
            {
                string email = $"{namePrefix}{index:D3}@example.test";
                Account account = new()
                {
                    Id = Guid.CreateVersion7(),
                    UserName = email,
                    NormalizedUserName = email.ToUpperInvariant(),
                    Email = email,
                    NormalizedEmail = email.ToUpperInvariant(),
                    EmailConfirmed = true,
                    Name = $"{namePrefix} {index:D3}",
                    Language = "en",
                    Status = AccountStatus.Active,
                    CreatedAt = now,
                };

                _ = platform.Users.Add(account);
                _ = platform.Memberships.Add(new Membership
                {
                    AccountId = account.Id,
                    OrganizationId = organizationId,
                    Role = MembershipRole.Member,
                    Status = MembershipStatus.Active,
                    CreatedAt = now,
                    JoinedAt = now,
                });
            }

            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    public static async Task AddAsync(IntegrationFixture fixture, Guid accountId, Guid organizationId, MembershipRole role, MembershipStatus status = MembershipStatus.Active)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        DateTimeOffset now = fixture.Time.GetStorableUtcNow();

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.Memberships.Add(new Membership
            {
                AccountId = accountId,
                OrganizationId = organizationId,
                Role = role,
                Status = status,
                CreatedAt = now,
                JoinedAt = now,
                BlockedAt = status == MembershipStatus.Blocked ? now : null,
                RemovedAt = status == MembershipStatus.Removed ? now : null,
            });
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }
}