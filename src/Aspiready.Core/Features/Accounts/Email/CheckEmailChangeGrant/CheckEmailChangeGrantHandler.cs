using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Infrastructure.Persistence;

namespace Aspiready.Core.Features.Accounts.Email.CheckEmailChangeGrant;

public static class CheckEmailChangeGrantHandler
{
    public static async Task<bool> HandleAsync(
        CheckEmailChangeGrantQuery query,
        PlatformDbContext platform,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(timeProvider);

        GrantRequirement requirement = GrantRequirement.ForAccount(query.AccountId, SensitiveOperations.EmailChange);

        return await SensitiveOperationGrantConsumer
            .IsUsableAsync(platform, requirement, query.GrantId, timeProvider.GetStorableUtcNow(), cancellationToken)
            .ConfigureAwait(false);
    }
}