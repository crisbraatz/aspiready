using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations.Delivery.SendInvitationEmail;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Aspiready.Core.Features.Invitations.Installer.PrepareInstallerInvitation;

public static class PrepareInstallerInvitationHandler
{
    public static async Task<(PrepareInstallerInvitationResult, SendInvitationEmailCommand?)> HandleAsync(
        PrepareInstallerInvitationCommand command,
        PlatformDbContext platform,
        TimeProvider timeProvider,
        IOptions<InvitationOptions> options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(options);

        if (await platform.PlatformAdministrators.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            return (Rejected(PrepareInstallerInvitationOutcome.AdministratorExists), null);
        }

        Guid? initialOrganizationId = await platform.Organizations
            .Where(organization => organization.IsInitial)
            .Select(organization => (Guid?)organization.Id)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (initialOrganizationId is null)
        {
            return (Rejected(PrepareInstallerInvitationOutcome.InitialOrganizationMissing), null);
        }

        DateTimeOffset now = timeProvider.GetUtcNow();

        Invitation? pending = await platform.Invitations
            .AsNoTracking()
            .SingleOrDefaultAsync(invitation => invitation.Kind == InvitationKind.Installer && invitation.State == InvitationState.Pending, cancellationToken)
            .ConfigureAwait(false);

        if (pending is not null && pending.ExpiresAt > now)
        {
            SendInvitationEmailCommand? resend = pending.SentAt is null ? new SendInvitationEmailCommand(pending.Id) : null;

            return (new PrepareInstallerInvitationResult(PrepareInstallerInvitationOutcome.AlreadyPending, pending.Id), resend);
        }

        if (pending is not null)
        {
            _ = await platform.Invitations
                .Where(invitation => invitation.Id == pending.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(invitation => invitation.State, InvitationState.Expired), cancellationToken)
                .ConfigureAwait(false);
        }

        Invitation created = CreateInvitation(command, initialOrganizationId.Value, now, options.Value.InstallerValidity);

        _ = platform.Invitations.Add(created);
        _ = platform.AuditEntries.Add(CreateAuditEntry(created, now));

        return (new PrepareInstallerInvitationResult(PrepareInstallerInvitationOutcome.Prepared, created.Id), new SendInvitationEmailCommand(created.Id));
    }

    private static Invitation CreateInvitation(PrepareInstallerInvitationCommand command, Guid organizationId, DateTimeOffset now, TimeSpan validity)
    {
        string email = command.Email.Trim();

        return new Invitation
        {
            Id = Guid.CreateVersion7(now),
            Kind = InvitationKind.Installer,
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            OrganizationId = organizationId,
            GrantsPlatformAdministrator = true,
            OrganizationRole = MembershipRole.Administrator,
            State = InvitationState.Pending,
            Language = command.Language,
            CreatedAt = now,
            ExpiresAt = now + validity,
        };
    }

    private static AuditEntry CreateAuditEntry(Invitation invitation, DateTimeOffset now)
    {
        return new AuditEntry
        {
            Id = Guid.CreateVersion7(now),
            OccurredAt = now,
            Action = AuditActions.InvitationPrepared,
            OrganizationId = invitation.OrganizationId,
            SubjectId = invitation.Id,
        };
    }

    private static PrepareInstallerInvitationResult Rejected(PrepareInstallerInvitationOutcome outcome)
    {
        return new PrepareInstallerInvitationResult(outcome, InvitationId: null);
    }
}