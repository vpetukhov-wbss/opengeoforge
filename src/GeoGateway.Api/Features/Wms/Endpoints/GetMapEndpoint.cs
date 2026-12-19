using GeoGateway.Api.Features.AccessControl;
using GeoGateway.Api.Features.AccessControl.Authorization;
using GeoGateway.Api.Features.Wms.Configuration;
using GeoGateway.Api.Features.Wms.Errors;
using GeoGateway.Api.Features.Wms.Rendering;
using GeoGateway.Api.Features.Wms.Requests;
using Microsoft.Extensions.Options;

namespace GeoGateway.Api.Features.Wms.Endpoints;

internal static class GetMapEndpoint
{
    internal static void Map(IEndpointRouteBuilder endpoints) => endpoints.MapGet("/maps/wms", HandleAsync)
        .WithGroupName("v1").WithTags("WMS").WithName("GetWmsMap")
        .WithSummary("Render one approved reference layer as a bounded PNG")
        .WithDescription("GetMap, WMS 1.1.1/1.3.0, EPSG:4326/3857. Requires ogf.maps.read and the exact LAYERS grant in secured mode. Geographic axis order follows version. No-store; only named reference styles; no vendor filters or arbitrary upstreams.")
        .WithLayerAccess(LayerOperation.Render, layerQueryParameter: "LAYERS")
        .Produces(StatusCodes.Status200OK, contentType: "image/png")
        .ProducesValidationProblem().ProducesProblem(StatusCodes.Status500InternalServerError)
        .ProducesProblem(StatusCodes.Status502BadGateway).ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    private static async Task<IResult> HandleAsync([AsParameters] WmsParameters parameters, HttpContext context,
        WmsRenderer renderer, IOptions<WmsOptions> options, CancellationToken cancellationToken)
    {
        var read = WmsRequestReader.Read(parameters, context.Request.Query);
        if (read.Request is not { } request) return WmsProblems.Invalid(context, read.Failures);
        if (!options.Value.Enabled) return WmsProblems.Unavailable(context);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(options.Value.RenderTimeoutSeconds));
        try
        {
            var image = await renderer.RenderAsync(request, deadline.Token);
            context.Response.Headers.XContentTypeOptions = "nosniff";
            return TypedResults.Bytes(image, "image/png");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return WmsProblems.Timeout(context); }
        catch (Exception exception) when (exception is HttpRequestException or IOException or WmsUpstreamException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return WmsProblems.Upstream(context);
        }
    }
}
