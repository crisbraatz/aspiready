using Microsoft.Net.Http.Headers;

namespace Aspiready.Api.Infrastructure;

internal sealed class NoStoreMiddleware(RequestDelegate next)
{
    private const string NoStore = "no-store";

    private static readonly string[] SensitivePrefixes = ["/api/invitations", "/api/account", "/api/auth", "/api/support", "/api/platform", "/api/organizations", "/api/accounts"];

    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (SensitivePrefixes.Any(prefix => context.Request.Path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase)))
        {
            context.Response.OnStarting(
                state =>
                {
                    HttpResponse response = (HttpResponse)state;

                    if (!IsCacheableImage(response.HttpContext))
                    {
                        response.Headers[HeaderNames.CacheControl] = NoStore;
                    }

                    return Task.CompletedTask;
                },
                context.Response);
        }

        return next(context);
    }

    private static bool IsImagePath(HttpContext context, string prefix, string suffix)
    {
        return context.Request.Path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase)
            && context.Request.Path.Value!.EndsWith(suffix, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsCacheableImage(HttpContext context)
    {
        return context.Response.StatusCode == StatusCodes.Status200OK
            && HttpMethods.IsGet(context.Request.Method)
            && (IsImagePath(context, "/api/organizations", "/logo") || IsImagePath(context, "/api/accounts", "/photo"));
    }
}