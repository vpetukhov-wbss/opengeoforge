using GeoGateway.Api.Features.FeatureQueries.Configuration;
using GeoGateway.Api.Features.FeatureQueries.Configuration.Rules;
using GeoGateway.Api.Features.FeatureQueries.Data;
using GeoGateway.Api.Features.FeatureQueries.Endpoints;
using GeoGateway.Api.Features.FeatureQueries.OpenApi;
using GeoGateway.Api.Validation;
using Microsoft.Extensions.Options;

namespace GeoGateway.Api.Features.FeatureQueries;

internal static class FeatureQueryEndpoints
{
    internal static void AddFeatureQueries(this IServiceCollection services)
    {
        services.AddSingleton<IValidationRule<FeatureQueryOptions>, QueryDatabaseEndpointRule>();
        services.AddSingleton<IValidationRule<FeatureQueryOptions>, QueryDatabaseSecretRule>();
        services.AddSingleton<IValidateOptions<FeatureQueryOptions>, RuleOptionsValidator<FeatureQueryOptions>>();
        services.AddOptions<FeatureQueryOptions>().BindConfiguration(FeatureQueryOptions.SectionName).ValidateOnStart();
        services.AddSingleton<FeatureQueryStore>();
        services.AddOpenApi("v1", options => options.AddSchemaTransformer<FeatureQuerySchemaTransformer>());
    }

    internal static void MapFeatureQueries(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1").WithGroupName("v1").WithTags("Feature queries").AllowAnonymous()
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity).ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesProblem(StatusCodes.Status504GatewayTimeout).ProducesProblem(StatusCodes.Status500InternalServerError);
        ListFeaturesEndpoint.Map(group);
        GetFeatureEndpoint.Map(group);
        IdentifyFeaturesEndpoint.Map(group);
    }
}
