using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.OpenApi;

namespace Aspiready.Api.Infrastructure;

internal sealed class GeneralRateLimitResponseTransformer : IOpenApiOperationTransformer
{
    private const string TooManyRequests = "429";

    private const string ProblemContentType = "application/problem+json";

    private const string RetryAfterHeader = "Retry-After";

    private const string GeneralDescription = "Too many requests overall (code `rateLimit.general`). The `Retry-After` header holds the seconds to wait.";

    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(context);

        if (context.Description.ActionDescriptor.EndpointMetadata.OfType<DisableRateLimitingAttribute>().Any())
        {
            return Task.CompletedTask;
        }

        operation.Responses ??= [];

        OpenApiResponse response;

        if (operation.Responses.TryGetValue(TooManyRequests, out IOpenApiResponse? existing))
        {
            if (existing is not OpenApiResponse existingResponse)
            {
                return Task.CompletedTask;
            }

            response = existingResponse;
            response.Description = $"{response.Description} It also answers with code `rateLimit.general` when the general limits are exceeded.";
        }
        else
        {
            OpenApiSchemaReference schema = new(nameof(ProblemDetails), context.Document);
            response = new OpenApiResponse
            {
                Description = GeneralDescription,
                Content = new Dictionary<string, OpenApiMediaType>(StringComparer.Ordinal) { [ProblemContentType] = new OpenApiMediaType { Schema = schema } },
            };
            operation.Responses[TooManyRequests] = response;
        }

        response.Headers ??= new Dictionary<string, IOpenApiHeader>(StringComparer.Ordinal);
        _ = response.Headers.TryAdd(RetryAfterHeader, new OpenApiHeader
        {
            Description = "The seconds to wait before trying again.",
            Schema = new OpenApiSchema { Type = JsonSchemaType.Integer },
        });

        return Task.CompletedTask;
    }
}