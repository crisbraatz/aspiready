using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Platform;
using Aspiready.Core.Features.Platform.Bootstrap.RunBootstrap;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Storage;
using Aspiready.Core.Infrastructure.Tenancy;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Npgsql;

namespace Aspiready.Tests.Infrastructure;

internal static class BootstrapTestSupport
{
    public static BootstrapRunner CreateRunner(IHost host, IntegrationFixture fixture, BootstrapOptions bootstrap, LocalizationOptions? localization = null, ObjectStorage? storage = null, OrganizationOptions? organizations = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(bootstrap);

        IServiceProvider services = host.Services;

        return new BootstrapRunner(
            services.GetRequiredService<IServiceScopeFactory>(),
            services.GetRequiredService<NpgsqlDataSource>(),
            services.GetRequiredService<OrganizationDatabaseProvisioner>(),
            services.GetRequiredService<OrganizationTenantSource>(),
            storage ?? services.GetRequiredService<ObjectStorage>(),
            fixture.Time,
            Options.Create(bootstrap),
            Options.Create(localization ?? new LocalizationOptions()),
            Options.Create(organizations ?? new OrganizationOptions()),
            services.GetRequiredService<ILogger<BootstrapRunner>>());
    }

    public static async Task AddPlatformAdministratorAsync(IntegrationFixture fixture, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        DateTimeOffset now = fixture.Time.GetUtcNow();
        Account account = new()
        {
            Id = Guid.CreateVersion7(now),
            UserName = "existing-administrator@example.test",
            NormalizedUserName = "EXISTING-ADMINISTRATOR@EXAMPLE.TEST",
            Email = "existing-administrator@example.test",
            NormalizedEmail = "EXISTING-ADMINISTRATOR@EXAMPLE.TEST",
            EmailConfirmed = true,
            Name = "Existing Administrator",
            Language = SupportedLanguage.English,
            Status = AccountStatus.Active,
            CreatedAt = now,
        };

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.Users.Add(account);
            _ = platform.PlatformAdministrators.Add(new PlatformAdministrator { AccountId = account.Id, GrantedAt = now });
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public static async Task<Invitation> SeedPendingInvitationAsync(IntegrationFixture fixture, string email, string language, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        DateTimeOffset now = fixture.Time.GetUtcNow();
        Organization organization = new() { Id = Guid.CreateVersion7(now), Status = OrganizationStatus.NeedsConfiguration, IsInitial = true, CreatedAt = now };
        Invitation invitation = new()
        {
            Id = Guid.CreateVersion7(now),
            Kind = InvitationKind.Installer,
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            OrganizationId = organization.Id,
            GrantsPlatformAdministrator = true,
            OrganizationRole = MembershipRole.Administrator,
            State = InvitationState.Pending,
            Language = language,
            CreatedAt = now,
            ExpiresAt = now.AddHours(24),
        };

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.Organizations.Add(organization);
            _ = platform.Invitations.Add(invitation);
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return invitation;
    }

    public static async Task<Invitation> ReadInvitationAsync(IntegrationFixture fixture, Guid invitationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Invitations.AsNoTracking().SingleAsync(invitation => invitation.Id == invitationId, cancellationToken).ConfigureAwait(false);
        }
    }

    public static async Task<int> CountAuditEntriesAsync(IntegrationFixture fixture, string? action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.AuditEntries.CountAsync(entry => action == null || entry.Action == action, cancellationToken).ConfigureAwait(false);
        }
    }
}