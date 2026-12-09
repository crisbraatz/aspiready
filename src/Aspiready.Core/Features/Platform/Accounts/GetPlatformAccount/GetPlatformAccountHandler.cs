using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.Extensions.Options;

namespace Aspiready.Core.Features.Platform.Accounts.GetPlatformAccount;

public static class GetPlatformAccountHandler
{
    public static async Task<GetPlatformAccountResult> HandleAsync(
        GetPlatformAccountQuery query,
        PlatformDbContext platform,
        IOptions<SessionOptions> sessionOptions,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(sessionOptions);
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (!await PlatformAccess.IsActiveAdministratorAsync(platform, query.AccountId, cancellationToken).ConfigureAwait(false))
        {
            return GetPlatformAccountResult.Forbidden;
        }

        PlatformAccountDetail? detail = await PlatformAccountDetails.LoadAsync(platform, sessionOptions.Value, timeProvider.GetStorableUtcNow(), query.AccountId, query.TargetAccountId, cancellationToken).ConfigureAwait(false);

        return detail is null ? GetPlatformAccountResult.NotFound : new GetPlatformAccountResult(PlatformAccountQueryOutcome.Found, detail);
    }
}