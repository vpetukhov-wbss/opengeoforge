namespace GeoGateway.Api.Tests.Infrastructure.Startup;

internal sealed record StartupProbeRequest
{
    public string ServiceName { get; init; } = "OpenGeoForge";
    public IReadOnlyList<string> Arguments { get; init; } = [];
}
