namespace GeoGateway.Api.Features.FeatureQueries.Requests;

internal sealed record FeatureQueryInput
{
    public required string LayerId { get; init; }
    public required FeatureOperation Operation { get; init; }
    public required IQueryCollection Parameters { get; init; }
    public string? FeatureId { get; init; }
}
