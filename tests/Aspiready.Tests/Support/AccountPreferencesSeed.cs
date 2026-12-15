using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Support;

internal static class AccountPreferencesSeed
{
    public static async Task SetAsync(IntegrationFixture fixture, Guid accountId, string language, AccountAppearance appearance)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = await platform.Users
                .Where(account => account.Id == accountId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(account => account.Language, language)
                        .SetProperty(account => account.Appearance, appearance),
                    TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }
}