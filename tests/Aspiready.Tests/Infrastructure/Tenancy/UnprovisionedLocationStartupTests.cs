using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Aspiready.Tests.Infrastructure.Tenancy;

[Trait("Category", "Integration")]
public sealed class UnprovisionedLocationStartupTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ALocationThatWasNeverMigratedDoesNotStopTheWorkerOrTheApi()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        await fixture.DiscardWorkerAsync().ConfigureAwait(true);
        Guid organizationId = await SeedUnprovisionedAsync(fixture, cancellationToken).ConfigureAwait(true);

        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi();
        await using (api.ConfigureAwait(true))
        {
            OrganizationTenantSource workerTenants = worker.Services.GetRequiredService<OrganizationTenantSource>();
            await workerTenants.RefreshAsync().ConfigureAwait(true);

            Assert.Empty(workerTenants.AllActiveByTenant());
            Assert.NotNull(api.Services.GetRequiredService<OrganizationTenantSource>());
        }

        Assert.NotEqual(Guid.Empty, organizationId);
    }

    [Fact]
    public async Task OnlyProvisionedLocationsAreRegistered()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        Guid provisioned = await SeedUnprovisionedAsync(fixture, cancellationToken).ConfigureAwait(true);
        OrganizationDatabaseProvisioner provisioner = worker.Services.GetRequiredService<OrganizationDatabaseProvisioner>();

        _ = await provisioner.ProvisionAsync(provisioned, cancellationToken).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            DatabaseLocation location = platform.DatabaseLocations.Single(candidate => candidate.OrganizationId == provisioned);
            location.LastMigratedAt = fixture.Time.GetUtcNow();
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(true);
        }

        _ = await SeedUnprovisionedAsync(fixture, cancellationToken).ConfigureAwait(true);

        OrganizationTenantSource tenants = worker.Services.GetRequiredService<OrganizationTenantSource>();
        await tenants.RefreshAsync().ConfigureAwait(true);

        _ = Assert.Single(tenants.AllActiveByTenant());
    }

    private static async Task<Guid> SeedUnprovisionedAsync(IntegrationFixture fixture, CancellationToken cancellationToken)
    {
        DateTimeOffset now = fixture.Time.GetUtcNow();
        Guid organizationId = Guid.CreateVersion7(now);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.Organizations.Add(new Organization { Id = organizationId, Status = OrganizationStatus.NeedsConfiguration, CreatedAt = now });
            _ = platform.DatabaseLocations.Add(new DatabaseLocation { OrganizationId = organizationId, DatabaseName = OrganizationDatabaseName.For(organizationId) });
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return organizationId;
    }
}