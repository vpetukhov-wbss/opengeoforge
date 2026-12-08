using System.Text.Json.Serialization;
using GeoGateway.Api.Infrastructure.Http.Rules;
using GeoGateway.Api.Validation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;

namespace GeoGateway.Api.Infrastructure.Http;

internal static class PublicApi
{
    internal static void AddPublicApi(this IServiceCollection services)
    {
        services.AddProblemDetails();
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
        services.ConfigureHttpJsonOptions(options => options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);
        services.AddOpenApi("v1", options =>
        {
            options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;
            options.ShouldInclude = description => description.GroupName == "v1";
            options.AddSchemaTransformer((schema, context, _) =>
            {
                if (context.JsonTypeInfo.Type == typeof(ProblemDetails) || context.JsonTypeInfo.Type == typeof(HttpValidationProblemDetails))
                {
                    schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
                    schema.Properties["traceId"] = new OpenApiSchema { Type = JsonSchemaType.String };
                    schema.Required ??= new HashSet<string>();
                    schema.Required.Add("traceId");
                }
                return Task.CompletedTask;
            });
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "OpenGeoForge application API";
                document.Info.Version = "v1";
                document.Info.Description = "Curated reference-layer metadata and bounded GeoJSON feature/identify queries. Secured deployments require a signed access token, operation scope and exact layer grant; an optional deployment tenant is checked from the signed token.";
                document.Servers = [new OpenApiServer { Url = "/" }];
                return Task.CompletedTask;
            });
        });
    }

    internal static void UsePublicApiErrors(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            await next(context);
        });
        app.UseExceptionHandler(errorApp => errorApp.Run(context => TypedResults.Problem(new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred.",
            Instance = context.Request.Path,
            Extensions = { ["traceId"] = context.TraceIdentifier }
        }).ExecuteAsync(context)));
        app.UseStatusCodePages(context => TypedResults.Problem(new ProblemDetails
        {
            Status = context.HttpContext.Response.StatusCode,
            Instance = context.HttpContext.Request.Path,
            Extensions = { ["traceId"] = context.HttpContext.TraceIdentifier }
        }).ExecuteAsync(context.HttpContext));
    }

    internal static void MapPublicOpenApi(this IEndpointRouteBuilder endpoints)
    {
        var validation = new ValidatingRule<HttpContext>(new PublishedDocumentRule());
        endpoints.MapOpenApi().AllowAnonymous().AddEndpointFilter((context, next) =>
        {
            var failures = validation.Validate(context.HttpContext);
            return failures.Count == 0 ? next(context) : ValueTask.FromResult<object?>(TypedResults.Problem(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "API document not found",
                Type = "urn:opengeoforge:problem:document-not-found",
                Detail = failures[0],
                Instance = context.HttpContext.Request.Path,
                Extensions = { ["traceId"] = context.HttpContext.TraceIdentifier }
            }));
        });
    }
}
