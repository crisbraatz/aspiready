using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.RecoveryKey;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Platform;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Aspiready.Core.Features.Invitations.Acceptance.AcceptInvitation;

public static partial class AcceptInvitationHandler
{
    public static async Task<AcceptInvitationResult> HandleAsync(
        AcceptInvitationCommand command,
        PlatformDbContext platform,
        UserManager<Account> userManager,
        IUserPasskeyStore<Account> passkeyStore,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        ILogger<AcceptInvitationCommand> logger,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(userManager);
        ArgumentNullException.ThrowIfNull(passkeyStore);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        DateTimeOffset now = timeProvider.GetUtcNow();

        Invitation? invitation = await platform.Invitations
            .SingleOrDefaultAsync(candidate => candidate.Id == command.InvitationId, cancellationToken)
            .ConfigureAwait(false);

        AcceptInvitationResult? rejection = await DecideAsync(command, invitation, platform, userManager, now, cancellationToken).ConfigureAwait(false);

        if (rejection is not null)
        {
            return rejection;
        }

        Invitation accepted = invitation!;
        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);
        GeneratedRecoveryKey recoveryKey = RecoveryKeyGenerator.Generate();
        Account account = CreateAccount(command, accepted, recoveryKey, now);

        IdentityResult created = await userManager.CreateAsync(account).ConfigureAwait(false);

        if (!created.Succeeded)
        {
            LogAccountRejected(logger, accepted.Id, string.Join(',', created.Errors.Select(error => error.Code)));

            return AcceptInvitationResult.Invalid;
        }

        await passkeyStore.AddOrUpdatePasskeyAsync(account, command.Passkey, cancellationToken).ConfigureAwait(false);
        Record(platform, accepted, account, clientAddressHash, now);

        StartedDeviceSession session = DeviceSessionStarter.Start(platform, account.Id, command.UserAgent, clientAddressHash, now);
        await DeviceSessionEnder.EndByTokenHashAsync(platform, command.PreviousSessionTokenHash, cancellationToken).ConfigureAwait(false);

        return new AcceptInvitationResult(AcceptInvitationOutcome.Created, account.Id, recoveryKey.Value, session.SessionId, session.Token, accepted.OrganizationId);
    }

    private static async Task<AcceptInvitationResult?> DecideAsync(
        AcceptInvitationCommand command,
        Invitation? invitation,
        PlatformDbContext platform,
        UserManager<Account> userManager,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        bool administratorExists = await platform.PlatformAdministrators.AnyAsync(cancellationToken).ConfigureAwait(false);
        bool matches = TokenHasher.AreEqual(invitation?.TokenHash, command.TokenHash);
        InvitationAccessOutcome access = InvitationAccess.Evaluate(matches ? invitation : null, administratorExists, now);

        if (access == InvitationAccessOutcome.Expired)
        {
            return AcceptInvitationResult.Expired;
        }

        if (access != InvitationAccessOutcome.Valid)
        {
            return AcceptInvitationResult.Invalid;
        }

        if (invitation!.Kind == InvitationKind.Member && !await IsOrganizationActiveAsync(platform, invitation.OrganizationId, cancellationToken).ConfigureAwait(false))
        {
            return AcceptInvitationResult.Invalid;
        }

        bool emailTaken = await userManager.FindByEmailAsync(invitation.Email).ConfigureAwait(false) is not null;
        bool accountExists = await userManager.FindByIdAsync(command.AccountId.ToString()).ConfigureAwait(false) is not null;

        return emailTaken || accountExists ? AcceptInvitationResult.Invalid : null;
    }

    private static Task<bool> IsOrganizationActiveAsync(PlatformDbContext platform, Guid organizationId, CancellationToken cancellationToken)
    {
        return platform.Organizations.AnyAsync(organization => organization.Id == organizationId && organization.Status == OrganizationStatus.Active, cancellationToken);
    }

    private static void Record(PlatformDbContext platform, Invitation invitation, Account account, string clientAddressHash, DateTimeOffset now)
    {
        if (invitation.GrantsPlatformAdministrator)
        {
            _ = platform.PlatformAdministrators.Add(new PlatformAdministrator { AccountId = account.Id, GrantedAt = now });
        }

        _ = platform.Memberships.Add(new Membership
        {
            AccountId = account.Id,
            OrganizationId = invitation.OrganizationId,
            Role = invitation.OrganizationRole,
            Status = MembershipStatus.Active,
            CreatedAt = now,
            JoinedAt = now,
        });

        invitation.State = InvitationState.Accepted;
        invitation.AcceptedAt = now;
        invitation.AcceptedByAccountId = account.Id;

        _ = platform.AuditEntries.Add(AuditEntries.ByAccount(AuditActions.InvitationAccepted, invitation.OrganizationId, invitation.Id, account.Id, clientAddressHash, now));
        _ = platform.AuditEntries.Add(AuditEntries.ByAccount(AuditActions.MembershipGranted, invitation.OrganizationId, account.Id, account.Id, clientAddressHash, now));
    }

    private static Account CreateAccount(AcceptInvitationCommand command, Invitation invitation, GeneratedRecoveryKey recoveryKey, DateTimeOffset now)
    {
        return new Account
        {
            Id = command.AccountId,
            UserName = invitation.Email,
            Email = invitation.Email,
            EmailConfirmed = true,
            Name = command.Name.Trim(),
            Language = command.Language ?? invitation.Language,
            Status = AccountStatus.Active,
            RecoveryKeyHash = recoveryKey.Hash,
            RecoveryKeyCreatedAt = now,
            CreatedAt = now,
        };
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "Account for invitation {InvitationId} was rejected by identity validation: {Codes}.")]
    private static partial void LogAccountRejected(ILogger logger, Guid invitationId, string codes);
}