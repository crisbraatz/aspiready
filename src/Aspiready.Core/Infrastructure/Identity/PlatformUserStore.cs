using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace Aspiready.Core.Infrastructure.Identity;

public sealed class PlatformUserStore : UserOnlyStore<Account, PlatformDbContext, Guid, IdentityUserClaim<Guid>, IdentityUserLogin<Guid>, IdentityUserToken<Guid>, IdentityUserPasskey<Guid>>
{
    public const string AuthenticatorKeyPurpose = "Accounts.Totp.AuthenticatorKey";

    public const string AuthenticatorKeyLoginProvider = "[AspNetUserStore]";

    public const string AuthenticatorKeyName = "AuthenticatorKey";

    private readonly IDataProtector _authenticatorKeyProtector;

    public PlatformUserStore(PlatformDbContext context, IdentityErrorDescriber describer, IDataProtectionProvider dataProtection)
        : base(context, describer)
    {
        ArgumentNullException.ThrowIfNull(dataProtection);

        AutoSaveChanges = false;
        _authenticatorKeyProtector = dataProtection.CreateProtector(AuthenticatorKeyPurpose);
    }

    public override Task SetAuthenticatorKeyAsync(Account user, string key, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(key);

        return base.SetAuthenticatorKeyAsync(user, _authenticatorKeyProtector.Protect(key), cancellationToken);
    }

    public override async Task<string?> GetAuthenticatorKeyAsync(Account user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);

        string? pending = PendingAuthenticatorKeyScope.KeyFor(user.Id);

        if (pending is not null)
        {
            return pending;
        }

        string? stored = await base.GetAuthenticatorKeyAsync(user, cancellationToken).ConfigureAwait(false);

        return stored is null ? null : _authenticatorKeyProtector.Unprotect(stored);
    }
}