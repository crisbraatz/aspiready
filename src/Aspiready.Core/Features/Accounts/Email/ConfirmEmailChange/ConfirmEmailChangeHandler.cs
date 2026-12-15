using Aspiready.Core.Common.Security;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts.Email.SendEmailChangedNotice;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Email.ConfirmEmailChange;

public static class ConfirmEmailChangeHandler
{
    private static readonly string AbsentHash = TokenHasher.Hash("email-change-absent");

    public static async Task<(ConfirmEmailChangeOutcome, SendEmailChangedNoticeCommand?)> HandleAsync(
        ConfirmEmailChangeCommand command,
        PlatformDbContext platform,
        IUserEmailStore<Account> emailStore,
        ILookupNormalizer normalizer,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(emailStore);
        ArgumentNullException.ThrowIfNull(normalizer);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        string code = EmailChangeCode.Normalize(command.Code) ?? throw new ArgumentException("The code format is not valid.", nameof(command));
        DateTimeOffset now = timeProvider.GetStorableUtcNow();

        await AccountRowLock.AcquireAsync(platform, command.AccountId, cancellationToken).ConfigureAwait(false);

        Account? account = await platform.Users
            .SingleOrDefaultAsync(candidate => candidate.Id == command.AccountId && candidate.Status == AccountStatus.Active, cancellationToken)
            .ConfigureAwait(false);

        AccountEmailChange? change = await platform.AccountEmailChanges
            .SingleOrDefaultAsync(candidate => candidate.AccountId == command.AccountId && candidate.State == EmailChangeState.CodePending, cancellationToken)
            .ConfigureAwait(false);

        if (account is null || change is null || !IsProven(change, code, now))
        {
            RecordFailure(platform, change, now);

            return (ConfirmEmailChangeOutcome.CodeInvalid, null);
        }

        if (await IsTakenAsync(platform, account.Id, change.NormalizedNewEmail, cancellationToken).ConfigureAwait(false))
        {
            _ = platform.AccountEmailChanges.Remove(change);

            return (ConfirmEmailChangeOutcome.Unavailable, null);
        }

        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);

        await ApplyAsync(platform, emailStore, normalizer, account, change, now, cancellationToken).ConfigureAwait(false);

        _ = platform.AuditEntries.Add(AuditEntries.ByPlatform(AuditActions.AccountEmailChanged, account.Id, account.Id, clientAddressHash, now));

        return (ConfirmEmailChangeOutcome.Confirmed, new SendEmailChangedNoticeCommand(change.Id, now));
    }

    private static bool IsProven(AccountEmailChange change, string code, DateTimeOffset now)
    {
        bool codeMatches = TokenHasher.AreEqual(EmailChangeCode.Hash(change.Id, code), change.CodeHash ?? AbsentHash);
        bool codeIsFresh = change.CodeIssuedAt is { } issuedAt && issuedAt + AccountEmailChange.Lifetime > now;

        return codeMatches & codeIsFresh & IsLive(change, now) & !change.AddressInUse;
    }

    private static bool IsLive(AccountEmailChange change, DateTimeOffset now)
    {
        return change.ExpiresAt > now && change.FailedAttempts < AccountEmailChange.MaxFailedAttempts;
    }

    private static void RecordFailure(PlatformDbContext platform, AccountEmailChange? change, DateTimeOffset now)
    {
        if (change is null || !IsLive(change, now))
        {
            return;
        }

        change.FailedAttempts++;

        if (change.FailedAttempts >= AccountEmailChange.MaxFailedAttempts)
        {
            _ = platform.AccountEmailChanges.Remove(change);
        }
    }

    private static async Task<bool> IsTakenAsync(PlatformDbContext platform, Guid accountId, string normalizedEmail, CancellationToken cancellationToken)
    {
        return await platform.Users
            .AnyAsync(other => other.Id != accountId && (other.NormalizedUserName == normalizedEmail || other.NormalizedEmail == normalizedEmail), cancellationToken)
            .ConfigureAwait(false);
    }

    private static async Task ApplyAsync(
        PlatformDbContext platform,
        IUserEmailStore<Account> emailStore,
        ILookupNormalizer normalizer,
        Account account,
        AccountEmailChange change,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        string? normalizedEmail = normalizer.NormalizeEmail(change.NewEmail);

        change.PreviousEmail = account.Email;
        change.State = EmailChangeState.Confirmed;
        change.CodeHash = null;
        change.ExpiresAt = now + AccountEmailChange.NoticeRetention;

        await emailStore.SetEmailAsync(account, change.NewEmail, cancellationToken).ConfigureAwait(false);
        await emailStore.SetNormalizedEmailAsync(account, normalizedEmail, cancellationToken).ConfigureAwait(false);
        await emailStore.SetEmailConfirmedAsync(account, confirmed: true, cancellationToken).ConfigureAwait(false);
        await emailStore.SetUserNameAsync(account, change.NewEmail, cancellationToken).ConfigureAwait(false);
        await emailStore.SetNormalizedUserNameAsync(account, normalizedEmail, cancellationToken).ConfigureAwait(false);

        account.ConcurrencyStamp = Guid.NewGuid().ToString("N");

        _ = await platform.AccountRecoveries
            .Where(recovery => recovery.AccountId == account.Id)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}