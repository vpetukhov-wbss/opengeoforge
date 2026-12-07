using System.Globalization;

namespace GeoGateway.Api.Features.FeatureQueries.Requests;

internal static class FeatureQueryValues
{
    internal static bool TryDouble(string? text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);

    internal static double Double(IQueryCollection parameters, string key) => double.Parse(parameters[key].ToString(), CultureInfo.InvariantCulture);
}
