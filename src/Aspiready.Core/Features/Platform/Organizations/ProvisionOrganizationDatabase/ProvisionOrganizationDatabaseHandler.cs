using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Invitations.Delivery.SendInvitationEmail;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;

using JasperFx.Core;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Npgsql;

using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace Aspiready.Core.Features.Platform.Organizations.ProvisionOrganizationDatabase;

public static partial class ProvisionOrganizationDatabaseHandler
{
    public static void Configure(HandlerChain chain)
    {
        ArgumentNullException.ThrowIfNull(chain);

        _ = chain.OnException<NpgsqlException>().Or<TimeoutException>()
            .RetryWithCooldown(50.Milliseconds(), 100.Milliseconds(), 250.Milliseconds())
            .Then.ScheduleRetry(1.Minutes(), 5.Minutes(), 15.Minutes(), 1.Hours());
    }

    public static async Task<DatabaseLocation?> LoadAsync(ProvisionOrganizationDatabaseCommand command, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);

        return await platform.DatabaseLocations
            .SingleOrDefaultAsync(location => location.OrganizationId == command.OrganizationId, cancellationToken)
            .ConfigureAwait(false);
    }

    public static HandlerContinuation Validate(DatabaseLocation? location)
    {
        return location is { LastMigratedAt: null } ? HandlerContinuation.Continue : HandlerContinuation.Stop;
    }

    public static async Task<SendInvitationEmailCommand?> HandleAsync(
        ProvisionOrganizationDatabaseCommand command,
        DatabaseLocation location,
        PlatformDbContext platform,
        OrganizationDatabaseProvisioner provisioner,
        TimeProvider timeProvider,
        IOptions<InvitationOptions> invitationOptions,
        ILogger<ProvisionOrganizationDatabaseCommand> logger,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(location);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(provisioner);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(invitationOptions);
        ArgumentNullException.ThrowIfNull(logger);

        ProvisionedDatabase database = await provisioner.ProvisionAsync(command.OrganizationId, cancellationToken).ConfigureAwait(false);

        Invitation? invitation = await platform.Invitations
            .SingleOrDefaultAsync(
                candidate => candidate.OrganizationId == command.OrganizationId && candidate.Kind == InvitationKind.Organization && candidate.State == InvitationState.Pending,
                cancellationToken)
            .ConfigureAwait(false);

        DateTimeOffset now = timeProvider.GetUtcNow();

        location.SchemaVersion = database.SchemaVersion;
        location.LastMigratedAt = now;
        location.LastFailure = null;

        invitation?.ExpiresAt = now + invitationOptions.Value.OrganizationValidity;

        _ = platform.AuditEntries.Add(new AuditEntry
        {
            Id = Guid.CreateVersion7(now),
            OccurredAt = now,
            Action = AuditActions.OrganizationDatabaseProvisioned,
            OrganizationId = command.OrganizationId,
            SubjectId = command.OrganizationId,
        });

        LogProvisioned(logger, command.OrganizationId, database.SchemaVersion, invitation is not null);

        return invitation is { SentAt: null } ? new SendInvitationEmailCommand(invitation.Id) : null;
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Provisioned the database of organization {OrganizationId} at schema version {SchemaVersion} (pending invitation: {HasInvitation}).")]
    private static partial void LogProvisioned(ILogger logger, Guid organizationId, string schemaVersion, bool hasInvitation);
}