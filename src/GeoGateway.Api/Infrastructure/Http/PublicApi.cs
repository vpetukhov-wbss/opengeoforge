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
                document.Info.Description = "Public synthetic reference-layer metadata. Application features and map delivery are added by later roadmap issues.";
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
        app.UseExceptionHandler(errorApp => errorApp.Run(context => TypedResults.Problem(
            statusCode: StatusCodes.Status500InternalServerError, title: "An unexpected error occurred.",
            instance: context.Request.Path,
            extensions: new Dictionary<string, object?> { ["traceId"] = context.TraceIdentifier }).ExecuteAsync(context)));
        app.UseStatusCodePages(context => TypedResults.Problem(
            statusCode: context.HttpContext.Response.StatusCode,
            instance: context.HttpContext.Request.Path,
            extensions: new Dictionary<string, object?> { ["traceId"] = context.HttpContext.TraceIdentifier })
            .ExecuteAsync(context.HttpContext));
    }

    internal static void MapPublicOpenApi(this IEndpointRouteBuilder endpoints)
    {
        var validation = new ValidatingRule<HttpContext>(new PublishedDocumentRule());
        endpoints.MapOpenApi().AllowAnonymous().AddEndpointFilter((context, next) =>
        {
            var failures = validation.Validate(context.HttpContext);
            return failures.Count == 0 ? next(context) : ValueTask.FromResult<object?>(TypedResults.Problem(
                statusCode: StatusCodes.Status404NotFound, title: "API document not found",
                type: "urn:opengeoforge:problem:document-not-found", detail: failures[0],
                instance: context.HttpContext.Request.Path,
                extensions: new Dictionary<string, object?> { ["traceId"] = context.HttpContext.TraceIdentifier }));
        });
    }
}
