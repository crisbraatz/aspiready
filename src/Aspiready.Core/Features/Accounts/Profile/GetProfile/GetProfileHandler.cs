using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Profile.GetProfile;

public static class GetProfileHandler
{
    public static async Task<GetProfileResult> HandleAsync(GetProfileQuery query, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);

        AccountProfile? profile = await platform.Users
            .AsNoTracking()
            .Where(account => account.Id == query.AccountId && account.Status == AccountStatus.Active)
            .Select(account => new AccountProfile(account.Id, account.Name, account.Email!, account.PhotoObjectId, account.Language, account.Appearance, account.ProfileVersion))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return profile is null ? GetProfileResult.NotFound : new GetProfileResult(GetProfileOutcome.Found, profile);
    }
}