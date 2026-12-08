namespace GeoGateway.Api.Features.Wms.Requests;

internal sealed record WmsValidationInput
{
    public required WmsParameters Parameters { get; init; }
    public required IQueryCollection Query { get; init; }
    public WmsBounds? Bounds { get; init; }
}
