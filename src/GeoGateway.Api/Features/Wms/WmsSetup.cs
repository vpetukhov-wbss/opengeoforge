using GeoGateway.Api.Features.Wms.Configuration;
using GeoGateway.Api.Features.Wms.Configuration.Rules;
using GeoGateway.Api.Features.Wms.Endpoints;
using GeoGateway.Api.Features.Wms.OpenApi;
using GeoGateway.Api.Features.Wms.Readiness;
using GeoGateway.Api.Features.Wms.Rendering;
using GeoGateway.Api.Validation;
using Microsoft.Extensions.Options;

namespace GeoGateway.Api.Features.Wms;

internal static class WmsSetup
{
    internal const string RendererClientName = nameof(WmsRenderer);

    internal static void AddWms(this IServiceCollection services)
    {
        services.AddSingleton<IValidationRule<WmsOptions>, WmsOriginRule>();
        services.AddSingleton<IValidationRule<WmsOptions>, WmsTimeoutRule>();
        services.AddSingleton<IValidationRule<WmsOptions>, WmsReadinessRule>();
        services.AddSingleton<IValidateOptions<WmsOptions>, RuleOptionsValidator<WmsOptions>>();
        services.AddOptions<WmsOptions>().BindConfiguration(WmsOptions.SectionName).ValidateOnStart();
        services.AddOpenApi("v1", options => options.AddOperationTransformer<WmsOperationTransformer>());
        services.AddHttpClient<WmsRenderer>(RendererClientName, (provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<WmsOptions>>().Value;
            if (options.Enabled) client.BaseAddress = new Uri(options.Origin);
            client.Timeout = Timeout.InfiniteTimeSpan;
        }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            MaxConnectionsPerServer = 8,
            ConnectTimeout = TimeSpan.FromSeconds(3),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        });
        services.AddSingleton<WmsReadinessCheck>();
        services.AddHostedService<WmsReadinessMonitor>();
        services.AddHealthChecks().AddCheck<WmsReadinessCheck>("wms", tags: ["ready"]);
    }

    internal static void MapWms(this IEndpointRouteBuilder endpoints) => GetMapEndpoint.Map(endpoints);
}
