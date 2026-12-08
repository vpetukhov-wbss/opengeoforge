using GeoGateway.Api.Features.Wms.Publication;

namespace GeoGateway.Api.Features.Wms.Requests;

internal sealed record WmsMapRequest
{
    public required string Version { get; init; }
    public required WmsLayer Layer { get; init; }
    public required string Crs { get; init; }
    public required WmsBounds Bounds { get; init; }
    public required int Width { get; init; }
    public required int Height { get; init; }
    public required bool Transparent { get; init; }
}
