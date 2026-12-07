using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace GeoGateway.Api.Features.Wms.OpenApi;

internal sealed class WmsOperationTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        if (operation.OperationId == "GetWmsMap")
        {
            operation.Responses ??= new OpenApiResponses();
            operation.Responses["200"] = new OpenApiResponse
            {
                Description = "Bounded PNG with the requested dimensions; no-store.",
                Content = new Dictionary<string, OpenApiMediaType>
                {
                    ["image/png"] = new() { Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "binary" } }
                }
            };
        }
        return Task.CompletedTask;
    }
}
