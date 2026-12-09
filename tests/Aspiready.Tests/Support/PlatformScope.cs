using System.Security.Cryptography;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Platform;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Tests.Support;

internal static class PlatformScope
{
    public static async Task<T> RunAsync<T>(IServiceProvider services, Func<IServiceProvider, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(action);

        AsyncServiceScope scope = services.CreateAsyncScope();

        await using (scope.ConfigureAwait(false))
        {
            T result = await action(scope.ServiceProvider).ConfigureAwait(false);
            _ = await scope.ServiceProvider.GetRequiredService<PlatformDbContext>().SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

            return result;
        }
    }

    public static async Task EnsureInstallationSecretAsync(IServiceProvider services, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);

        _ = await RunAsync(services, async provider =>
        {
            PlatformDbContext platform = provider.GetRequiredService<PlatformDbContext>();

            if (await platform.InstallationSecrets.AnyAsync(TestContext.Current.CancellationToken).ConfigureAwait(false))
            {
                return platform;
            }

            _ = platform.InstallationSecrets.Add(new InstallationSecret
            {
                Key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(InstallationSecret.KeyByteLength)),
                CreatedAt = time.GetUtcNow(),
            });

            return platform;
        }).ConfigureAwait(false);
    }

    public static async Task<Guid> CreateAccountAsync(IServiceProvider services, string email = "totp@example.test", string name = "Totp Person")
    {
        return await RunAsync(services, async provider =>
        {
            Account account = new()
            {
                Id = Guid.CreateVersion7(),
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                Name = name,
                Language = "en",
                Status = AccountStatus.Active,
                CreatedAt = DateTimeOffset.UnixEpoch,
            };

            IdentityResult created = await provider.GetRequiredService<UserManager<Account>>().CreateAsync(account).ConfigureAwait(false);
            Assert.True(created.Succeeded);

            return account.Id;
        }).ConfigureAwait(false);
    }
}