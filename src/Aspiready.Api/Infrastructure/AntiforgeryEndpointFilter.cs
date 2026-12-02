using Microsoft.AspNetCore.Antiforgery;

namespace Aspiready.Api.Infrastructure;

internal sealed class AntiforgeryEndpointFilter(IAntiforgery antiforgery) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        HttpContext httpContext = context.HttpContext;

        if (HttpMethods.IsGet(httpContext.Request.Method) || HttpMethods.IsHead(httpContext.Request.Method) || HttpMethods.IsOptions(httpContext.Request.Method))
        {
            return await next(context).ConfigureAwait(false);
        }

        bool isValid = await antiforgery.IsRequestValidAsync(httpContext).ConfigureAwait(false);

        return isValid ? await next(context).ConfigureAwait(false) : ApiProblems.AntiforgeryInvalid();
    }
}