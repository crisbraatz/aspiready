using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Core.Infrastructure.Identity;

public static class IdentityStoreExtensions
{
    public static IdentityBuilder AddPlatformIdentity(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        IdentityBuilder identity = services
            .AddIdentityCore<Account>(options =>
            {
                PlatformIdentityOptions.Configure(options);
                options.User.RequireUniqueEmail = true;
            })
            .AddEntityFrameworkStores<PlatformDbContext>();

        _ = services.AddScoped<IUserStore<Account>>(serviceProvider => new PlatformUserStore(
            serviceProvider.GetRequiredService<PlatformDbContext>(),
            serviceProvider.GetRequiredService<IdentityErrorDescriber>()));
        _ = services.AddScoped(serviceProvider => (IUserPasskeyStore<Account>)serviceProvider.GetRequiredService<IUserStore<Account>>());

        return identity;
    }
}