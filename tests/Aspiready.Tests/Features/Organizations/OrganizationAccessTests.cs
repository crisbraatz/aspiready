using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

namespace Aspiready.Tests.Features.Organizations;

[Trait("Category", "Integration")]
public sealed class OrganizationAccessTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData(false, null, OrganizationAccessLevel.None)]
    [InlineData(true, null, OrganizationAccessLevel.PlatformAdministrator)]
    [InlineData(false, MembershipRole.Member, OrganizationAccessLevel.Member)]
    [InlineData(true, MembershipRole.Member, OrganizationAccessLevel.Member)]
    [InlineData(false, MembershipRole.Administrator, OrganizationAccessLevel.Administrator)]
    [InlineData(true, MembershipRole.Administrator, OrganizationAccessLevel.Administrator)]
    public void DecideCombinesTheFlagAndTheRole(bool platformAdministrator, MembershipRole? role, OrganizationAccessLevel expected)
    {
        Assert.Equal(expected, OrganizationAccess.Decide(platformAdministrator, role));
    }

    [Fact]
    public async Task ResolveReadsTheMembershipOfThatOrganizationOnly()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        DateTimeOffset now = fixture.Time.GetUtcNow();
        Guid administered = Guid.CreateVersion7(now);
        Guid foreign = Guid.CreateVersion7(now);
        Guid platformOnly = Guid.CreateVersion7(now);

        await BootstrapTestSupport.AddPlatformAdministratorAsync(fixture, cancellationToken).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Guid administratorAccount = platform.PlatformAdministrators.Select(administrator => administrator.AccountId).Single();

            _ = platform.Organizations.Add(new Organization { Id = administered, Status = OrganizationStatus.Active, CreatedAt = now });
            _ = platform.Organizations.Add(new Organization { Id = foreign, Status = OrganizationStatus.Active, CreatedAt = now });
            _ = platform.Memberships.Add(new Membership { AccountId = administratorAccount, OrganizationId = administered, Role = MembershipRole.Member, Status = MembershipStatus.Active, CreatedAt = now, JoinedAt = now });
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(true);

            Assert.Equal(OrganizationAccessLevel.Member, await OrganizationAccess.ResolveAsync(platform, administratorAccount, administered, cancellationToken).ConfigureAwait(true));
            Assert.Equal(OrganizationAccessLevel.PlatformAdministrator, await OrganizationAccess.ResolveAsync(platform, administratorAccount, foreign, cancellationToken).ConfigureAwait(true));
            Assert.Equal(OrganizationAccessLevel.None, await OrganizationAccess.ResolveAsync(platform, Guid.CreateVersion7(now), platformOnly, cancellationToken).ConfigureAwait(true));
            Assert.Equal(OrganizationAccessLevel.PlatformAdministrator, await OrganizationAccess.ResolveAsync(platform, administratorAccount, platformOnly, cancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task ABlockedAccountHasNoAccessEvenWithAnActiveMembership()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        DateTimeOffset now = fixture.Time.GetUtcNow();
        Guid organizationId = Guid.CreateVersion7(now);

        await BootstrapTestSupport.AddPlatformAdministratorAsync(fixture, cancellationToken).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Account account = platform.Users.Single();

            _ = platform.Organizations.Add(new Organization { Id = organizationId, Status = OrganizationStatus.Active, CreatedAt = now });
            _ = platform.Memberships.Add(new Membership { AccountId = account.Id, OrganizationId = organizationId, Role = MembershipRole.Administrator, Status = MembershipStatus.Active, CreatedAt = now, JoinedAt = now });
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(true);

            Assert.Equal(OrganizationAccessLevel.Administrator, await OrganizationAccess.ResolveAsync(platform, account.Id, organizationId, cancellationToken).ConfigureAwait(true));

            account.Status = AccountStatus.Blocked;
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(true);

            Assert.Equal(OrganizationAccessLevel.None, await OrganizationAccess.ResolveAsync(platform, account.Id, organizationId, cancellationToken).ConfigureAwait(true));
        }
    }

    [Theory]
    [InlineData(MembershipStatus.Active, OrganizationStatus.Active, MembershipRole.Administrator, OrganizationAccessLevel.Administrator)]
    [InlineData(MembershipStatus.Active, OrganizationStatus.Active, MembershipRole.Member, OrganizationAccessLevel.Member)]
    [InlineData(MembershipStatus.Blocked, OrganizationStatus.Active, MembershipRole.Administrator, OrganizationAccessLevel.None)]
    [InlineData(MembershipStatus.Removed, OrganizationStatus.Active, MembershipRole.Member, OrganizationAccessLevel.None)]
    [InlineData(MembershipStatus.Active, OrganizationStatus.Suspended, MembershipRole.Administrator, OrganizationAccessLevel.None)]
    [InlineData(MembershipStatus.Active, OrganizationStatus.NeedsConfiguration, MembershipRole.Administrator, OrganizationAccessLevel.None)]
    public async Task MemberAccessNeedsAnActiveMembershipOfAnActiveOrganization(MembershipStatus membershipStatus, OrganizationStatus organizationStatus, MembershipRole role, OrganizationAccessLevel expected)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        DateTimeOffset now = fixture.Time.GetUtcNow();
        Guid organizationId = Guid.CreateVersion7(now);
        await BootstrapTestSupport.AddPlatformAdministratorAsync(fixture, cancellationToken).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Guid accountId = platform.Users.Select(account => account.Id).Single();

            _ = platform.Organizations.Add(new Organization { Id = organizationId, Status = organizationStatus, CreatedAt = now });
            _ = platform.Memberships.Add(new Membership { AccountId = accountId, OrganizationId = organizationId, Role = role, Status = membershipStatus, CreatedAt = now, JoinedAt = now });
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(true);

            Assert.Equal(expected, await OrganizationAccess.ResolveForMembersAsync(platform, accountId, organizationId, cancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task APlatformAdministratorWithoutAMembershipHasNoMemberAccess()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        DateTimeOffset now = fixture.Time.GetUtcNow();
        Guid organizationId = Guid.CreateVersion7(now);
        await BootstrapTestSupport.AddPlatformAdministratorAsync(fixture, cancellationToken).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Guid accountId = platform.Users.Select(account => account.Id).Single();

            _ = platform.Organizations.Add(new Organization { Id = organizationId, Status = OrganizationStatus.Active, CreatedAt = now });
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(true);

            Assert.Equal(OrganizationAccessLevel.None, await OrganizationAccess.ResolveForMembersAsync(platform, accountId, organizationId, cancellationToken).ConfigureAwait(true));
            Assert.Equal(OrganizationAdministration.NotFound, await OrganizationAccess.ResolveForMemberAdministrationAsync(platform, accountId, organizationId, cancellationToken).ConfigureAwait(true));
        }
    }
}