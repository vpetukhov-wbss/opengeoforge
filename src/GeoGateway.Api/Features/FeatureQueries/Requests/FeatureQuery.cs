namespace GeoGateway.Api.Features.FeatureQueries.Requests;

internal sealed record FeatureQuery
{
    public required string LayerId { get; init; }
    public required FeatureOperation Operation { get; init; }
    public required int Limit { get; init; }
    public QueryBounds? Bounds { get; init; }
    public IdentifyLocation? Location { get; init; }
    public string? Name { get; init; }
    public Guid? FeatureId { get; init; }
    public string? Cursor { get; init; }
}
