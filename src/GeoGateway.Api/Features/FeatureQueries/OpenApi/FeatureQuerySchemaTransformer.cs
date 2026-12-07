using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using OpenGeoForge.Contracts.FeatureQueries.Models;
using OpenGeoForge.Contracts.FeatureQueries.Responses;

namespace GeoGateway.Api.Features.FeatureQueries.OpenApi;

internal sealed class FeatureQuerySchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        var type = context.JsonTypeInfo.Type;
        if (type == typeof(GeoJsonFeature) || type == typeof(GeoJsonFeatureCollection) ||
            typeof(GeoJsonGeometry).IsAssignableFrom(type))
        {
            schema.Required ??= new HashSet<string>();
            schema.Required.Add("type");
        }
        // Explicit array nesting avoids the generator's recursive-array fallback to untyped items.
        if (type == typeof(LineStringGeometry) || type == typeof(PolygonGeometry))
        {
            var position = new OpenApiSchema
            {
                Type = JsonSchemaType.Array,
                MinItems = 2,
                MaxItems = 2,
                Items = new OpenApiSchema { Type = JsonSchemaType.Number, Format = "double" }
            };
            schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
            schema.Properties["coordinates"] = type == typeof(LineStringGeometry)
                ? new OpenApiSchema { Type = JsonSchemaType.Array, MinItems = 2, Items = position }
                : new OpenApiSchema
                {
                    Type = JsonSchemaType.Array,
                    MinItems = 1,
                    Items = new OpenApiSchema { Type = JsonSchemaType.Array, MinItems = 4, Items = position }
                };
        }
        return Task.CompletedTask;
    }
}
