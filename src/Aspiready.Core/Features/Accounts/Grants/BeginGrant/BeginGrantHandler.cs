using System.Globalization;

using Aspiready.Core.Features.Accounts.Passkeys;
using Aspiready.Core.Features.Platform;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Grants.BeginGrant;

public static class BeginGrantHandler
{
    public static async Task<BeginGrantResult> HandleAsync(
        BeginGrantCommand command,
        PlatformDbContext platform,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(timeProvider);

        Account? account = await platform.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == command.AccountId, cancellationToken)
            .ConfigureAwait(false);

        BeginGrantResult? rejection = Decide(command, account);

        if (rejection is null && SensitiveOperations.IsPlatformAdministratorChange(command.Action) && !await PlatformAccess.IsActiveAdministratorAsync(platform, command.AccountId, cancellationToken).ConfigureAwait(false))
        {
            rejection = BeginGrantResult.Forbidden;
        }

        if (rejection is not null)
        {
            return rejection;
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        SensitiveOperationGrant grant = new()
        {
            Id = Guid.CreateVersion7(now),
            AccountId = command.AccountId,
            Action = command.Action,
            ResourceId = ResourceFor(command),
            OrganizationId = null,
            State = GrantState.Pending,
            CreatedAt = now,
            ExpiresAt = now + SensitiveOperationGrant.Lifetime,
        };

        _ = platform.SensitiveOperationGrants.Add(grant);
        PasskeyChallenges.Issue(platform, PasskeyChallengeKind.Grant, command.ChallengeHash, grant.Id, now);

        return new BeginGrantResult(BeginGrantOutcome.Created, grant.Id);
    }

    private static string ResourceFor(BeginGrantCommand command)
    {
        return SensitiveOperations.IsPlatformAdministratorChange(command.Action)
            ? Guid.ParseExact(command.ResourceId!, "D").ToString("D", CultureInfo.InvariantCulture)
            : command.ResourceId ?? command.AccountId.ToString();
    }

    private static BeginGrantResult? Decide(BeginGrantCommand command, Account? account)
    {
        return account is not { Status: AccountStatus.Active }
            ? BeginGrantResult.AccountNotFound
            : command.Action switch
            {
                SensitiveOperations.TotpEnable when account.TwoFactorEnabled => BeginGrantResult.AlreadyEnabled,
                SensitiveOperations.TotpDisable when !account.TwoFactorEnabled => BeginGrantResult.NotEnabled,
                _ => null,
            };
    }
}