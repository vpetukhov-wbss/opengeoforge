namespace GeoGateway.Api.Features.Wms.Requests;

internal readonly record struct WmsBounds
{
    public required double FirstMinimum { get; init; }
    public required double SecondMinimum { get; init; }
    public required double FirstMaximum { get; init; }
    public required double SecondMaximum { get; init; }
}
