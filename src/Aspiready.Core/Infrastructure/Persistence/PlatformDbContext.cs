using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Email;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Accounts.Passkeys;
using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Accounts.SignIn;
using Aspiready.Core.Features.Accounts.Totp;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Platform;
using Aspiready.Core.Infrastructure.Tenancy;

using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Infrastructure.Persistence;

public sealed class PlatformDbContext(DbContextOptions<PlatformDbContext> options)
    : IdentityUserContext<Account, Guid>(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = null!;

    public DbSet<DatabaseLocation> DatabaseLocations { get; set; } = null!;

    public DbSet<Organization> Organizations { get; set; } = null!;

    public DbSet<Membership> Memberships { get; set; } = null!;

    public DbSet<Invitation> Invitations { get; set; } = null!;

    public DbSet<PlatformAdministrator> PlatformAdministrators { get; set; } = null!;

    public DbSet<AuditEntry> AuditEntries { get; set; } = null!;

    public DbSet<InstallationSecret> InstallationSecrets { get; set; } = null!;

    public DbSet<DeviceSession> DeviceSessions { get; set; } = null!;

    public DbSet<SignInChallenge> SignInChallenges { get; set; } = null!;

    public DbSet<PasskeyChallenge> PasskeyChallenges { get; set; } = null!;

    public DbSet<SensitiveOperationGrant> SensitiveOperationGrants { get; set; } = null!;

    public DbSet<TotpCodeUse> TotpCodeUses { get; set; } = null!;

    public DbSet<AccountRecovery> AccountRecoveries { get; set; } = null!;

    public DbSet<AccountEmailChange> AccountEmailChanges { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        base.OnModelCreating(builder);

        _ = builder.ApplyConfigurationsFromAssembly(typeof(PlatformDbContext).Assembly, type => (type.Namespace?.StartsWith("Aspiready.Core.Features", StringComparison.Ordinal) == true || type == typeof(DatabaseLocationConfiguration)) && !OrganizationDbContext.IsOrganizationDatabaseConfiguration(type));
    }
}