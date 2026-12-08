using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Platform.Organizations.ProvisionOrganizationDatabase;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Aspiready.Core.Features.Platform.Organizations.CreateOrganization;

public static class CreateOrganizationHandler
{
    public static async Task<(CreateOrganizationResult, ProvisionOrganizationDatabaseCommand?)> HandleAsync(
        CreateOrganizationCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        IOptions<OrganizationOptions> organizationOptions,
        IOptions<InvitationOptions> invitationOptions,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(organizationOptions);
        ArgumentNullException.ThrowIfNull(invitationOptions);

        string name = OrganizationName.Clean(command.Name);
        string normalizedName = OrganizationName.Normalize(command.Name);

        CreateOrganizationOutcome? rejection = await DecideAsync(command, normalizedName, platform, organizationOptions.Value, cancellationToken).ConfigureAwait(false);

        if (rejection is { } outcome)
        {
            return (new CreateOrganizationResult(outcome, OrganizationId: null), null);
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);

        Organization organization = new()
        {
            Id = Guid.CreateVersion7(now),
            Name = name,
            NormalizedName = normalizedName,
            Status = OrganizationStatus.NeedsConfiguration,
            CreatedAt = now,
        };
        Invitation invitation = OrganizationInvitationFactory.CreatePending(organization.Id, command.ResponsibleEmail, command.Language, now, invitationOptions.Value.OrganizationValidity);

        _ = platform.Organizations.Add(organization);
        _ = platform.DatabaseLocations.Add(new DatabaseLocation { OrganizationId = organization.Id, DatabaseName = OrganizationDatabaseName.For(organization.Id) });
        _ = platform.Invitations.Add(invitation);
        _ = platform.AuditEntries.Add(AuditEntries.ByAccount(AuditActions.OrganizationCreated, organization.Id, organization.Id, command.AccountId, clientAddressHash, now));
        _ = platform.AuditEntries.Add(AuditEntries.ByAccount(AuditActions.InvitationPrepared, organization.Id, invitation.Id, command.AccountId, clientAddressHash, now));

        return (new CreateOrganizationResult(CreateOrganizationOutcome.Created, organization.Id), new ProvisionOrganizationDatabaseCommand(organization.Id));
    }

    private static async Task<CreateOrganizationOutcome?> DecideAsync(CreateOrganizationCommand command, string normalizedName, PlatformDbContext platform, OrganizationOptions options, CancellationToken cancellationToken)
    {
        if (!await platform.PlatformAdministrators.AnyAsync(administrator => administrator.AccountId == command.AccountId, cancellationToken).ConfigureAwait(false))
        {
            return CreateOrganizationOutcome.NotPlatformAdministrator;
        }

        if (!options.AllowMultiple && await platform.Organizations.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            return CreateOrganizationOutcome.MultipleNotAllowed;
        }

        bool taken = await platform.Organizations.AnyAsync(organization => organization.NormalizedName == normalizedName, cancellationToken).ConfigureAwait(false);

        return taken ? CreateOrganizationOutcome.NameTaken : null;
    }
}