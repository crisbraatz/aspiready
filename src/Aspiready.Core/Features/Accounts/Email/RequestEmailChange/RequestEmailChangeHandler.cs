using Aspiready.Core.Common.Security;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts.Email.SendEmailChangeCode;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Email.RequestEmailChange;

public static class RequestEmailChangeHandler
{
    public static async Task<(RequestEmailChangeResult, SendEmailChangeCodeCommand?)> HandleAsync(
        RequestEmailChangeCommand command,
        PlatformDbContext platform,
        ILookupNormalizer normalizer,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(normalizer);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        string email = command.Email ?? throw new ArgumentException("The e-mail is required.", nameof(command));
        DateTimeOffset now = timeProvider.GetStorableUtcNow();
        string normalizedEmail = normalizer.NormalizeEmail(email)!;

        await AccountRowLock.AcquireAsync(platform, command.AccountId, cancellationToken).ConfigureAwait(false);

        Account? account = await platform.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == command.AccountId && candidate.Status == AccountStatus.Active, cancellationToken)
            .ConfigureAwait(false);

        if (account is null)
        {
            return (RequestEmailChangeResult.GrantInvalid, null);
        }

        if (string.Equals(account.NormalizedEmail, normalizedEmail, StringComparison.Ordinal))
        {
            return (RequestEmailChangeResult.SameAddress, null);
        }

        bool noticePending = await platform.AccountEmailChanges
            .AnyAsync(change => change.AccountId == account.Id && change.State == EmailChangeState.Confirmed, cancellationToken)
            .ConfigureAwait(false);

        if (noticePending)
        {
            return (RequestEmailChangeResult.NoticePending, null);
        }

        GrantRequirement requirement = GrantRequirement.ForAccount(account.Id, SensitiveOperations.EmailChange);

        if (!await SensitiveOperationGrantConsumer.ConsumeAsync(platform, requirement, command.GrantId, now, cancellationToken).ConfigureAwait(false))
        {
            return (RequestEmailChangeResult.GrantInvalid, null);
        }

        AccountEmailChange change = await ReplacePendingChangeAsync(platform, account, email, normalizedEmail, now, cancellationToken).ConfigureAwait(false);

        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);

        _ = platform.AuditEntries.Add(AuditEntries.ByPlatform(AuditActions.EmailChangeRequested, account.Id, account.Id, clientAddressHash, now));

        RequestEmailChangeResult result = RequestEmailChangeResult.Requested(now + AccountEmailChange.ResendInterval, change.ExpiresAt);
        SendEmailChangeCodeCommand? delivery = command.CodeDeliveryAllowed ? new SendEmailChangeCodeCommand(change.Id, now) : null;

        return (result, delivery);
    }

    private static async Task<AccountEmailChange> ReplacePendingChangeAsync(PlatformDbContext platform, Account account, string email, string normalizedEmail, DateTimeOffset now, CancellationToken cancellationToken)
    {
        bool addressInUse = await platform.Users
            .AnyAsync(other => other.Id != account.Id && (other.NormalizedUserName == normalizedEmail || other.NormalizedEmail == normalizedEmail), cancellationToken)
            .ConfigureAwait(false);

        _ = await platform.AccountEmailChanges
            .Where(candidate => candidate.AccountId == account.Id)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        AccountEmailChange change = new()
        {
            Id = Guid.CreateVersion7(now),
            AccountId = account.Id,
            NewEmail = email,
            NormalizedNewEmail = normalizedEmail,
            AddressInUse = addressInUse,
            State = EmailChangeState.CodePending,
            CodeRequestedAt = now,
            Language = account.Language,
            CreatedAt = now,
            ExpiresAt = now + AccountEmailChange.Lifetime,
        };

        _ = platform.AccountEmailChanges.Add(change);

        return change;
    }
}