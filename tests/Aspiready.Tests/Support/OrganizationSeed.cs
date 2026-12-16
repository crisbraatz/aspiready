using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;
using Aspiready.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Aspiready.Tests.Support;

internal static class OrganizationSeed
{
    public static async Task<SeededOrganization> SeedAsync(IntegrationFixture fixture, string name, string responsibleEmail, string language = "en", InvitationState state = InvitationState.Pending, bool provisioned = false, OrganizationStatus status = OrganizationStatus.NeedsConfiguration, TimeSpan? validity = null, bool withToken = false)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        DateTimeOffset now = fixture.Time.GetUtcNow();
        Organization organization = new()
        {
            Id = Guid.CreateVersion7(now),
            Name = name,
            NormalizedName = OrganizationName.Normalize(name),
            Status = status,
            CreatedAt = now,
        };
        string schemaVersion = string.Empty;

        if (provisioned)
        {
            IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(false);

            schemaVersion = (await worker.Services.GetRequiredService<OrganizationDatabaseProvisioner>().ProvisionAsync(organization.Id, cancellationToken).ConfigureAwait(false)).SchemaVersion;
        }

        DatabaseLocation location = new()
        {
            OrganizationId = organization.Id,
            DatabaseName = OrganizationDatabaseName.For(organization.Id),
            SchemaVersion = schemaVersion,
            LastMigratedAt = provisioned ? now : null,
        };
        string? token = withToken ? InvitationToken.Generate() : null;
        Invitation invitation = new()
        {
            Id = Guid.CreateVersion7(now),
            Kind = InvitationKind.Organization,
            Email = responsibleEmail,
            NormalizedEmail = responsibleEmail.ToUpperInvariant(),
            OrganizationId = organization.Id,
            OrganizationRole = MembershipRole.Administrator,
            State = state,
            TokenHash = token is null ? null : TokenHasher.Hash(token),
            Language = language,
            CreatedAt = now,
            SentAt = token is null ? null : now,
            ExpiresAt = now + (validity ?? TimeSpan.FromHours(24)),
        };

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.Organizations.Add(organization);
            _ = platform.DatabaseLocations.Add(location);
            _ = platform.Invitations.Add(invitation);
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return new SeededOrganization(organization, invitation, token);
    }

    public static async Task ClearNameAsync(IntegrationFixture fixture, Guid organizationId)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = await platform.Organizations
                .Where(organization => organization.Id == organizationId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(organization => organization.Name, (string?)null).SetProperty(organization => organization.NormalizedName, (string?)null), TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }

    public static async Task WaitUntilSentAsync(IntegrationFixture fixture, Guid organizationId)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        await Eventually.HoldsAsync(
            async () => (await InvitationsAsync(fixture, organizationId).ConfigureAwait(false)).Any(invitation => invitation.State == InvitationState.Pending && invitation.SentAt is not null),
            "the pending invitation is sent").ConfigureAwait(false);
    }

    public static async Task<Invitation[]> InvitationsAsync(IntegrationFixture fixture, Guid organizationId)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Invitations
                .AsNoTracking()
                .Where(invitation => invitation.OrganizationId == organizationId)
                .OrderBy(invitation => invitation.CreatedAt)
                .ThenBy(invitation => invitation.Id)
                .ToArrayAsync(TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }
}