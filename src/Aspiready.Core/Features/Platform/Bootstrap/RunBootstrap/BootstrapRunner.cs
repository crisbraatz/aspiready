using System.Security.Cryptography;

using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations.Installer.PrepareInstallerInvitation;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Platform.Organizations.ProvisionOrganizationDatabase;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Storage;
using Aspiready.Core.Infrastructure.Tenancy;

using FluentValidation;
using FluentValidation.Results;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Npgsql;

using Wolverine;

namespace Aspiready.Core.Features.Platform.Bootstrap.RunBootstrap;

public sealed partial class BootstrapRunner(
    IServiceScopeFactory scopes,
    NpgsqlDataSource platformDataSource,
    OrganizationDatabaseProvisioner provisioner,
    OrganizationTenantSource tenants,
    ObjectStorage storage,
    TimeProvider timeProvider,
    IOptions<BootstrapOptions> bootstrapOptions,
    IOptions<LocalizationOptions> localizationOptions,
    IOptions<OrganizationOptions> organizationOptions,
    ILogger<BootstrapRunner> logger)
{
    public const long LockKey = 0x4153_5049_0002;

    private const int FailureMaxLength = 200;

    private const string StorageServiceUrlSetting = "Storage__ServiceUrl";

    private const string StorageBucketSetting = "Storage__Bucket";

    public async Task<BootstrapResult> RunAsync(CancellationToken cancellationToken)
    {
        AdvisoryLock advisoryLock = await AdvisoryLock.AcquireAsync(platformDataSource, LockKey, cancellationToken).ConfigureAwait(false);
        await using (advisoryLock.ConfigureAwait(false))
        {
            AsyncServiceScope scope = scopes.CreateAsyncScope();
            await using (scope.ConfigureAwait(false))
            {
                return await RunLockedAsync(scope.ServiceProvider, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static string FailureSummary(Exception exception)
    {
        string name = exception.GetType().Name;

        return name.Length <= FailureMaxLength ? name : name[..FailureMaxLength];
    }

    private async Task<BootstrapResult> RunLockedAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        PlatformDbContext platform = services.GetRequiredService<PlatformDbContext>();

        bool administratorExists = await platform.PlatformAdministrators.AnyAsync(cancellationToken).ConfigureAwait(false);
        BootstrapResult validation = Validate(administratorExists);

        if (!validation.Succeeded)
        {
            foreach (string diagnostic in validation.Diagnostics)
            {
                LogDiagnostic(logger, diagnostic);
            }

            return validation;
        }

        BootstrapResult mode = await ValidateOrganizationModeAsync(platform, cancellationToken).ConfigureAwait(false);

        if (!mode.Succeeded)
        {
            return mode;
        }

        BootstrapResult bucket = await EnsureBucketAsync(cancellationToken).ConfigureAwait(false);

        if (!bucket.Succeeded)
        {
            return bucket;
        }

        DateTimeOffset now = timeProvider.GetUtcNow();

        await EnsureInstallationSecretAsync(platform, now, cancellationToken).ConfigureAwait(false);
        (Organization initial, bool created) = await EnsureInitialOrganizationAsync(platform, now, cancellationToken).ConfigureAwait(false);

        _ = await provisioner.ProvisionAsync(initial.Id, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<Guid> unprovisioned = await MigrateOrganizationDatabasesAsync(platform, initial.Id, now, cancellationToken).ConfigureAwait(false);
        await tenants.RefreshAsync().ConfigureAwait(false);
        await QueueProvisioningAsync(services, unprovisioned).ConfigureAwait(false);

        if (!administratorExists)
        {
            await PrepareInstallerInvitationAsync(services, cancellationToken).ConfigureAwait(false);
        }

        LogCompleted(logger, initial.Id, created, administratorExists);

        return BootstrapResult.Success;
    }

    private async Task<BootstrapResult> ValidateOrganizationModeAsync(PlatformDbContext platform, CancellationToken cancellationToken)
    {
        if (organizationOptions.Value.AllowMultiple)
        {
            return BootstrapResult.Success;
        }

        int count = await platform.Organizations.CountAsync(cancellationToken).ConfigureAwait(false);

        if (count <= 1)
        {
            return BootstrapResult.Success;
        }

        string diagnostic = $"{OrganizationOptions.AllowMultipleSetting} is false but {count} organizations exist. Set it to true or remove the extra organizations.";
        LogDiagnostic(logger, diagnostic);

        return BootstrapResult.Failure([diagnostic]);
    }

    private async Task<BootstrapResult> EnsureBucketAsync(CancellationToken cancellationToken)
    {
        try
        {
            await storage.EnsureBucketAsync(cancellationToken).ConfigureAwait(false);

            return BootstrapResult.Success;
        }
        catch (ObjectStorageUnavailableException)
        {
            string diagnostic = $"Object storage is unreachable. Check {StorageServiceUrlSetting} and {StorageBucketSetting}.";
            LogDiagnostic(logger, diagnostic);

            return BootstrapResult.Failure([diagnostic]);
        }
    }

    private BootstrapResult Validate(bool administratorExists)
    {
        BootstrapOptionsValidator validator = new();
        BootstrapOptions options = bootstrapOptions.Value;

        ValidationResult result = administratorExists
            ? validator.Validate(options)
            : validator.Validate(options, strategy => strategy.IncludeRuleSets(BootstrapOptionsValidator.InstallerRuleSet).IncludeRulesNotInRuleSet());

        return result.IsValid
            ? BootstrapResult.Success
            : BootstrapResult.Failure([.. result.Errors.Select(error => error.ErrorMessage)]);
    }

    private static async Task EnsureInstallationSecretAsync(PlatformDbContext platform, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await platform.InstallationSecrets.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        _ = platform.InstallationSecrets.Add(new InstallationSecret
        {
            Key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(InstallationSecret.KeyByteLength)),
            CreatedAt = now,
        });
        _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Organization Initial, bool Created)> EnsureInitialOrganizationAsync(PlatformDbContext platform, DateTimeOffset now, CancellationToken cancellationToken)
    {
        Organization? existing = await platform.Organizations
            .SingleOrDefaultAsync(organization => organization.IsInitial, cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            await EnsureLocationAsync(platform, existing.Id, cancellationToken).ConfigureAwait(false);

            return (existing, false);
        }

        Organization initial = new()
        {
            Id = Guid.CreateVersion7(now),
            Status = OrganizationStatus.NeedsConfiguration,
            IsInitial = true,
            CreatedAt = now,
        };

        _ = platform.Organizations.Add(initial);
        _ = platform.DatabaseLocations.Add(new DatabaseLocation { OrganizationId = initial.Id, DatabaseName = OrganizationDatabaseName.For(initial.Id) });
        _ = platform.AuditEntries.Add(new AuditEntry
        {
            Id = Guid.CreateVersion7(now),
            OccurredAt = now,
            Action = AuditActions.BootstrapCompleted,
            OrganizationId = initial.Id,
        });
        _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return (initial, true);
    }

    private static async Task EnsureLocationAsync(PlatformDbContext platform, Guid organizationId, CancellationToken cancellationToken)
    {
        if (await platform.DatabaseLocations.AnyAsync(location => location.OrganizationId == organizationId, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        _ = platform.DatabaseLocations.Add(new DatabaseLocation { OrganizationId = organizationId, DatabaseName = OrganizationDatabaseName.For(organizationId) });
        _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<Guid>> MigrateOrganizationDatabasesAsync(PlatformDbContext platform, Guid initialOrganizationId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        List<DatabaseLocation> locations = await platform.DatabaseLocations.ToListAsync(cancellationToken).ConfigureAwait(false);
        List<Guid> unprovisioned = [];

        foreach (DatabaseLocation location in locations)
        {
            if (location.LastMigratedAt is null && location.OrganizationId != initialOrganizationId)
            {
                unprovisioned.Add(location.OrganizationId);

                continue;
            }

            try
            {
                location.SchemaVersion = await provisioner.MigrateAsync(location.DatabaseName, cancellationToken).ConfigureAwait(false);
                location.LastMigratedAt = now;
                location.LastFailure = null;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                location.LastFailure = FailureSummary(exception);
                LogMigrationFailed(logger, location.OrganizationId, location.LastFailure);
            }
        }

        _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return unprovisioned;
    }

    private async Task QueueProvisioningAsync(IServiceProvider services, IReadOnlyList<Guid> organizationIds)
    {
        if (organizationIds.Count == 0)
        {
            return;
        }

        IMessageBus bus = services.GetRequiredService<IMessageBus>();

        foreach (Guid organizationId in organizationIds)
        {
            await bus.PublishAsync(new ProvisionOrganizationDatabaseCommand(organizationId)).ConfigureAwait(false);
            LogQueued(logger, organizationId);
        }
    }

    private async Task PrepareInstallerInvitationAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        BootstrapOptions bootstrap = bootstrapOptions.Value;
        LocalizationOptions localization = localizationOptions.Value;

        string language = InstallerInvitationLanguage.Resolve(localization.Mode, localization.Language, bootstrap.InstallerLanguage);
        IMessageBus bus = services.GetRequiredService<IMessageBus>();

        PrepareInstallerInvitationResult result = await bus
            .InvokeAsync<PrepareInstallerInvitationResult>(new PrepareInstallerInvitationCommand(bootstrap.InstallerEmail!, language), cancellationToken)
            .ConfigureAwait(false);

        LogInvitation(logger, result.Outcome);
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Error, Message = "Bootstrap configuration problem: {Diagnostic}")]
    private static partial void LogDiagnostic(ILogger logger, string diagnostic);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "Organization {OrganizationId} database migration failed: {Failure}")]
    private static partial void LogMigrationFailed(ILogger logger, Guid organizationId, string failure);

    [LoggerMessage(EventId = 3, Level = LogLevel.Information, Message = "Installer invitation outcome: {Outcome}")]
    private static partial void LogInvitation(ILogger logger, PrepareInstallerInvitationOutcome outcome);

    [LoggerMessage(EventId = 4, Level = LogLevel.Information, Message = "Bootstrap completed for initial organization {OrganizationId} (created: {Created}, administrator exists: {AdministratorExists}).")]
    private static partial void LogCompleted(ILogger logger, Guid organizationId, bool created, bool administratorExists);

    [LoggerMessage(EventId = 5, Level = LogLevel.Information, Message = "Organization {OrganizationId} was never provisioned; its provisioning was queued again.")]
    private static partial void LogQueued(ILogger logger, Guid organizationId);
}