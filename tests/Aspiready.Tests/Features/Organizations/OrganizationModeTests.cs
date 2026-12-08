using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Platform.Bootstrap.RunBootstrap;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

namespace Aspiready.Tests.Features.Organizations;

[Trait("Category", "Integration")]
public sealed class OrganizationModeTests : IAsyncLifetime
{
    private const string InstallerEmail = "installer@example.test";

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        _ = await fixture.GetWorkerAsync().ConfigureAwait(false);

        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task SingleModeRefusesToStartWhileMoreThanOneOrganizationExists()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        await SeedOrganizationsAsync(fixture, 2, cancellationToken).ConfigureAwait(true);

        BootstrapResult result = await BootstrapTestSupport.CreateRunner(worker, fixture, new BootstrapOptions { InstallerEmail = InstallerEmail }, organizations: new OrganizationOptions { AllowMultiple = false })
            .RunAsync(cancellationToken).ConfigureAwait(true);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Contains(OrganizationOptions.AllowMultipleSetting, StringComparison.Ordinal));
        Assert.Equal(2, await CountOrganizationsAsync(fixture, cancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task MultipleModeAcceptsSeveralOrganizations()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        await SeedOrganizationsAsync(fixture, 2, cancellationToken).ConfigureAwait(true);

        BootstrapResult result = await BootstrapTestSupport.CreateRunner(worker, fixture, new BootstrapOptions { InstallerEmail = InstallerEmail }, organizations: new OrganizationOptions { AllowMultiple = true })
            .RunAsync(cancellationToken).ConfigureAwait(true);

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task SingleModeAcceptsASingleOrganization()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        BootstrapResult result = await BootstrapTestSupport.CreateRunner(worker, fixture, new BootstrapOptions { InstallerEmail = InstallerEmail }, organizations: new OrganizationOptions { AllowMultiple = false })
            .RunAsync(cancellationToken).ConfigureAwait(true);

        Assert.True(result.Succeeded);
        Assert.Equal(1, await CountOrganizationsAsync(fixture, cancellationToken).ConfigureAwait(true));
    }

    private static async Task SeedOrganizationsAsync(IntegrationFixture fixture, int count, CancellationToken cancellationToken)
    {
        DateTimeOffset now = fixture.Time.GetUtcNow();
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            for (int index = 0; index < count; index++)
            {
                _ = platform.Organizations.Add(new Organization { Id = Guid.CreateVersion7(now), Status = OrganizationStatus.Active, IsInitial = index == 0, CreatedAt = now });
            }

            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<int> CountOrganizationsAsync(IntegrationFixture fixture, CancellationToken cancellationToken)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Organizations.CountAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}