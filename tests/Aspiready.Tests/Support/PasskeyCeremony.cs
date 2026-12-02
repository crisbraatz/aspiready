using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Tests.Support;

internal sealed class PasskeyCeremony(IServiceProvider services)
{
    private readonly Dictionary<string, string> _cookies = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, string> Cookies => _cookies;

    public async Task<T> RunAsync<T>(Func<SignInManager<Account>, Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        AsyncServiceScope scope = services.CreateAsyncScope();

        await using (scope.ConfigureAwait(false))
        {
            DefaultHttpContext context = new() { RequestServices = scope.ServiceProvider };

            context.Request.Scheme = "https";
            context.Request.Host = new HostString("localhost");
            context.Request.Headers.Origin = "https://localhost";
            context.Request.Headers.Cookie = string.Join("; ", _cookies.Select(cookie => $"{cookie.Key}={cookie.Value}"));
            scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = context;

            SignInManager<Account> signInManager = scope.ServiceProvider.GetRequiredService<SignInManager<Account>>();

            try
            {
                T result = await action(signInManager).ConfigureAwait(false);
                _ = await scope.ServiceProvider.GetRequiredService<PlatformDbContext>().SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

                return result;
            }
            finally
            {
                Remember(context);
            }
        }
    }

    public void Restore(string name, string value)
    {
        _cookies[name] = value;
    }

    public void Forget(string name)
    {
        _ = _cookies.Remove(name);
    }

    private void Remember(HttpContext context)
    {
        foreach (string header in context.Response.Headers.SetCookie.OfType<string>())
        {
            string pair = header.Split(';', 2)[0];
            int separator = pair.IndexOf('=', StringComparison.Ordinal);
            string name = pair[..separator];
            string value = pair[(separator + 1)..];

            if (value.Length == 0)
            {
                _ = _cookies.Remove(name);
            }
            else
            {
                _cookies[name] = value;
            }
        }
    }
}