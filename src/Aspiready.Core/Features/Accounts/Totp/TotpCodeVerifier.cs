using Aspiready.Core.Common.Security;
using Aspiready.Core.Infrastructure.Identity;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Totp;

public sealed class TotpCodeVerifier(UserManager<Account> userManager, PlatformDbContext platform)
{
    public const int CodeLength = 6;

    public static readonly TimeSpan ReplayWindow = TimeSpan.FromMinutes(5);

    public async Task<TotpVerificationResult> VerifyAsync(Account account, string? code, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);

        string? normalized = Normalize(code);

        if (normalized is null)
        {
            return TotpVerificationResult.Malformed;
        }

        string? key = await userManager.GetAuthenticatorKeyAsync(account).ConfigureAwait(false);

        if (string.IsNullOrEmpty(key))
        {
            return TotpVerificationResult.Rejected;
        }

        bool matches = await userManager.VerifyTwoFactorTokenAsync(account, userManager.Options.Tokens.AuthenticatorTokenProvider, normalized).ConfigureAwait(false);

        return await ClaimIfMatchedAsync(account.Id, normalized, matches, now, cancellationToken).ConfigureAwait(false);
    }

    public async Task<TotpVerificationResult> VerifyPendingAsync(Account account, string pendingKey, string? code, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentException.ThrowIfNullOrEmpty(pendingKey);

        string? normalized = Normalize(code);

        if (normalized is null)
        {
            return TotpVerificationResult.Malformed;
        }

        bool matches;

        using (PendingAuthenticatorKeyScope.Begin(account.Id, pendingKey))
        {
            matches = await userManager.VerifyTwoFactorTokenAsync(account, userManager.Options.Tokens.AuthenticatorTokenProvider, normalized).ConfigureAwait(false);
        }

        return await ClaimIfMatchedAsync(account.Id, normalized, matches, now, cancellationToken).ConfigureAwait(false);
    }

    public static string? Normalize(string? code)
    {
        string? withoutSpaces = code?.Replace(" ", string.Empty, StringComparison.Ordinal);

        return withoutSpaces is { Length: CodeLength } && withoutSpaces.All(char.IsAsciiDigit) ? withoutSpaces : null;
    }

    private async Task<TotpVerificationResult> ClaimIfMatchedAsync(Guid accountId, string code, bool matches, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!matches)
        {
            return TotpVerificationResult.Rejected;
        }

        bool claimed = await ClaimAsync(accountId, code, now, cancellationToken).ConfigureAwait(false);

        return claimed ? TotpVerificationResult.Valid : TotpVerificationResult.Rejected;
    }

    private async Task<bool> ClaimAsync(Guid accountId, string code, DateTimeOffset now, CancellationToken cancellationToken)
    {
        string codeHash = TokenHasher.Hash(code);
        DateTimeOffset expiresAt = now + ReplayWindow;

        int inserted = await platform.Database
            .ExecuteSqlAsync($"""
                INSERT INTO "TotpCodeUses" ("AccountId", "CodeHash", "UsedAt", "ExpiresAt")
                VALUES ({accountId}, {codeHash}, {now}, {expiresAt})
                ON CONFLICT ("AccountId", "CodeHash") DO NOTHING
                """, cancellationToken)
            .ConfigureAwait(false);

        return inserted == 1;
    }
}