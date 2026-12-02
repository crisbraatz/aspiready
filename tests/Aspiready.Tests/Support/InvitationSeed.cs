using System.Security.Cryptography;

using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Platform;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

namespace Aspiready.Tests.Support;

internal static class InvitationSeed
{
    public const string DefaultEmail = "installer@example.test";

    public static async Task<SeededInvitation> InstallerAsync(IntegrationFixture fixture, string email = DefaultEmail, string language = "en", TimeSpan? validity = null)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        DateTimeOffset now = fixture.Time.GetUtcNow();
        string token = InvitationToken.Generate();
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
            TokenHash = TokenHasher.Hash(token),
            Language = language,
            CreatedAt = now,
            SentAt = now,
            ExpiresAt = now + (validity ?? TimeSpan.FromHours(24)),
        };

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.Organizations.Add(organization);
            _ = platform.InstallationSecrets.Add(new InstallationSecret
            {
                Key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(InstallationSecret.KeyByteLength)),
                CreatedAt = now,
            });
            _ = platform.Invitations.Add(invitation);
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return new SeededInvitation(invitation, token);
    }
}