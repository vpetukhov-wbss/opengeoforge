namespace GeoGateway.Api.Features.FeatureQueries.Requests;

internal sealed record FeatureQueryReadResult(FeatureQuery? Query, IReadOnlyList<string> Failures);
