using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Aspiready.Api.Infrastructure;

internal sealed class RequestBodyDescriptionTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);

        if (operation.RequestBody is OpenApiRequestBody body)
        {
            body.Description = null;
        }

        return Task.CompletedTask;
    }
}