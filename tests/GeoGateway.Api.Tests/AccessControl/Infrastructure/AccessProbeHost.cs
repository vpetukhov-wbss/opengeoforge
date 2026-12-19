using GeoGateway.Api.Features.AccessControl;
using GeoGateway.Api.Features.AccessControl.Authorization;
using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Features.Administration;
using GeoGateway.Api.Features.Catalog;
using GeoGateway.Api.Features.FeatureQueries.Configuration;
using GeoGateway.Api.Infrastructure.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GeoGateway.Api.Tests.AccessControl.Infrastructure;

internal static class AccessProbeHost
{
    // Test-only handlers exercise the shared middleware; they do not add public map routes.
    internal static async Task<WebApplication> StartAsync(AccessProbeRequest request)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddOptions<FeatureQueryOptions>();
        builder.Services.AddSingleton<PublishedLayerCatalog>();
        builder.Services.AddPublicApi();
        builder.Services.AddAccessControl();
        builder.Services.AddAdministration();
        builder.Services.Configure<AccessControlOptions>(options =>
        {
            options.Enabled = true;
            options.Issuer = TestTokenIssuer.Issuer;
            options.Audience = TestTokenIssuer.Audience;
            options.SigningKeysFile = request.Issuer.PublicKeysPath;
            options.TenantId = "tenant-a";
        });
        builder.Services.Configure<AccessLimitsOptions>(request.ConfigureLimits);
        var app = builder.Build();
        app.UsePublicApiErrors();
        app.UseAccessControl();
        app.MapGet("/api/v1/probe/{layerId}", (Delegate)request.Handler).WithLayerAccess(LayerOperation.Query);
        app.MapGet("/maps/probe/{layerId}", () => TypedResults.Ok()).WithLayerAccess(LayerOperation.Render);
        app.MapGet("/api/v1/unscoped", () => TypedResults.Ok());
        app.MapGet("/health/probe", () => TypedResults.Ok()).AllowAnonymous();
        await app.StartAsync(CancellationToken.None);
        return app;
    }
}
