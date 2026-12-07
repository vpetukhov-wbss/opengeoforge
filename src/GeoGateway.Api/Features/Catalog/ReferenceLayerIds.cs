namespace GeoGateway.Api.Features.Catalog;

internal static class ReferenceLayerIds
{
    internal const string Points = "reference-points";
    internal const string Lines = "reference-lines";
    internal const string Polygons = "reference-polygons";
    internal static IReadOnlyList<string> All { get; } = Array.AsReadOnly<string>([Points, Lines, Polygons]);
}
