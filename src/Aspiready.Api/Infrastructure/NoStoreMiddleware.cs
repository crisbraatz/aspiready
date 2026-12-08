using Microsoft.Net.Http.Headers;

namespace Aspiready.Api.Infrastructure;

internal sealed class NoStoreMiddleware(RequestDelegate next)
{
    private const string NoStore = "no-store";

    private static readonly string[] SensitivePrefixes = ["/api/invitations", "/api/account", "/api/auth", "/api/support", "/api/platform", "/api/organizations"];

    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (SensitivePrefixes.Any(prefix => context.Request.Path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase)))
        {
            context.Response.OnStarting(
                state =>
                {
                    HttpResponse response = (HttpResponse)state;

                    if (!IsCacheableLogo(response.HttpContext))
                    {
                        response.Headers[HeaderNames.CacheControl] = NoStore;
                    }

                    return Task.CompletedTask;
                },
                context.Response);
        }

        return next(context);
    }

    private static bool IsCacheableLogo(HttpContext context)
    {
        return context.Response.StatusCode == StatusCodes.Status200OK
            && HttpMethods.IsGet(context.Request.Method)
            && context.Request.Path.StartsWithSegments("/api/organizations", StringComparison.OrdinalIgnoreCase)
            && context.Request.Path.Value!.EndsWith("/logo", StringComparison.OrdinalIgnoreCase);
    }
}