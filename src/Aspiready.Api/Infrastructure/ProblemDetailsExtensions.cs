namespace Aspiready.Api.Infrastructure;

internal static class ProblemDetailsExtensions
{
    public static WebApplicationBuilder AddApiProblemDetails(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.Services.AddProblemDetails();
        _ = builder.Services.AddExceptionHandler<ProblemDetailsExceptionHandler>();

        _ = builder.Services.AddOpenApi(options =>
        {
            _ = options.AddOperationTransformer<RequestBodyDescriptionTransformer>();
            _ = options.AddOperationTransformer<GeneralRateLimitResponseTransformer>();
            _ = options.AddSchemaTransformer<ProblemDetailsSchemaTransformer>();
        });

        return builder;
    }
}