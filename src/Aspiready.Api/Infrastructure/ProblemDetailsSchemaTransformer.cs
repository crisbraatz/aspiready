using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Aspiready.Api.Infrastructure;

internal sealed class ProblemDetailsSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(context);

        if (context.JsonTypeInfo.Type != typeof(ProblemDetails))
        {
            return Task.CompletedTask;
        }

        schema.Properties ??= new Dictionary<string, IOpenApiSchema>(StringComparer.Ordinal);
        schema.Properties[ApiProblems.CodeExtension] = new OpenApiSchema
        {
            Type = JsonSchemaType.String,
            Description = "A stable machine-readable code such as invitation.invalid. Clients translate it instead of showing the title.",
        };
        schema.Properties["errors"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Description = "Field errors keyed by the field name. Each value lists the codes of that field.",
            AdditionalProperties = new OpenApiSchema
            {
                Type = JsonSchemaType.Array,
                Items = new OpenApiSchema { Type = JsonSchemaType.String },
            },
        };

        schema.Properties[ApiProblems.BlockersExtension] = BlockersSchema();

        return Task.CompletedTask;
    }

    private static OpenApiSchema BlockersSchema()
    {
        return new OpenApiSchema
        {
            Type = JsonSchemaType.Array,
            Description = "Only with the code account.deletion.blocked: what stops the account from being deleted.",
            Items = new OpenApiSchema
            {
                Type = JsonSchemaType.Object,
                Properties = new Dictionary<string, IOpenApiSchema>(StringComparer.Ordinal)
                {
                    ["kind"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "Either platformAdministrator or organizationAdministrator." },
                    ["organizationId"] = new OpenApiSchema { Type = JsonSchemaType.String | JsonSchemaType.Null, Format = "uuid" },
                    ["organizationName"] = new OpenApiSchema { Type = JsonSchemaType.String | JsonSchemaType.Null },
                    ["organizationStatus"] = new OpenApiSchema { Type = JsonSchemaType.String | JsonSchemaType.Null, Description = "Either needsConfiguration, active or suspended." },
                },
            },
        };
    }
}