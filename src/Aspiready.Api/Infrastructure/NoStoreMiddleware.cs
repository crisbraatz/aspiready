using Microsoft.Net.Http.Headers;

namespace Aspiready.Api.Infrastructure;

internal sealed class NoStoreMiddleware(RequestDelegate next)
{
    private const string NoStore = "no-store";

    private static readonly string[] SensitivePrefixes = ["/api/invitations", "/api/account", "/api/auth", "/api/support"];

    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (SensitivePrefixes.Any(prefix => context.Request.Path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase)))
        {
            context.Response.OnStarting(
                state =>
                {
                    ((HttpResponse)state).Headers[HeaderNames.CacheControl] = NoStore;

                    return Task.CompletedTask;
                },
                context.Response);
        }

        return next(context);
    }
}