using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts.Recovery.SendRecoveryCodeEmail;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Recovery.StartRecovery;

public static class StartRecoveryHandler
{
    public static async Task<(StartRecoveryResult, SendRecoveryCodeEmailCommand?)> HandleAsync(
        StartRecoveryCommand command,
        PlatformDbContext platform,
        ILookupNormalizer normalizer,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(normalizer);
        ArgumentNullException.ThrowIfNull(timeProvider);

        string email = command.Email ?? throw new ArgumentException("The e-mail is required.", nameof(command));
        string emailHash = string.IsNullOrEmpty(command.EmailHash)
            ? throw new ArgumentException("The e-mail hash is required.", nameof(command))
            : command.EmailHash;

        DateTimeOffset now = timeProvider.GetStorableUtcNow();
        string normalizedEmail = normalizer.NormalizeEmail(email)!;

        Guid? accountId = await platform.Users
            .AsNoTracking()
            .Where(account => account.NormalizedEmail == normalizedEmail)
            .Select(account => (Guid?)account.Id)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (command.PreviousRecoveryId is { } previousId)
        {
            _ = await platform.AccountRecoveries
                .Where(recovery => recovery.Id == previousId)
                .ExecuteDeleteAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        AccountRecovery recovery = new()
        {
            Id = Guid.CreateVersion7(now),
            AccountId = accountId,
            EmailHash = emailHash,
            Stage = RecoveryStage.ProofPending,
            StateVersion = Guid.NewGuid(),
            CodeRequestedAt = now,
            CreatedAt = now,
            ExpiresAt = now + AccountRecovery.Lifetime,
        };

        _ = platform.AccountRecoveries.Add(recovery);

        StartRecoveryResult result = new(recovery.Id, recovery.StateVersion, now + AccountRecovery.ResendInterval, recovery.ExpiresAt);
        SendRecoveryCodeEmailCommand? delivery = command.CodeDeliveryAllowed ? new SendRecoveryCodeEmailCommand(recovery.Id, now) : null;

        return (result, delivery);
    }
}