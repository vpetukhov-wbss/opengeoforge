using System.Globalization;

namespace GeoGateway.Api.Features.FeatureQueries.Requests;

internal readonly record struct QueryBounds
{
    public required double West { get; init; }
    public required double South { get; init; }
    public required double East { get; init; }
    public required double North { get; init; }

    internal static bool TryParse(string? text, out QueryBounds bounds)
    {
        bounds = default;
        if (text is null || text.Length > 160)
        {
            return false;
        }
        var parts = text.Split(',');
        if (parts.Length != 4)
        {
            return false;
        }
        var coordinates = new double[4];
        for (var index = 0; index < parts.Length; index++)
        {
            if (!double.TryParse(parts[index], NumberStyles.Float, CultureInfo.InvariantCulture, out coordinates[index]) ||
                !double.IsFinite(coordinates[index]))
            {
                return false;
            }
        }
        bounds = new() { West = coordinates[0], South = coordinates[1], East = coordinates[2], North = coordinates[3] };
        return true;
    }
}
