using GeoGateway.Api.Features.Wms.Requests;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Wms.Rules;

internal sealed class WmsParameterShapeRule : IValidationRule<WmsValidationInput>
{
    private static readonly HashSet<string> Keys = new(["SERVICE", "REQUEST", "VERSION", "LAYERS", "STYLES", "FORMAT", "SRS", "CRS", "BBOX", "WIDTH", "HEIGHT", "TRANSPARENT"], StringComparer.OrdinalIgnoreCase);
    public string ErrorMessage => "Only documented WMS parameters are accepted, once each, with at most 160 characters per value; URLs, filters, SLD, tiles and vendor options are not accepted.";
    public bool IsSatisfiedBy(WmsValidationInput value) => value.Query.Count <= Keys.Count && value.Query.All(pair =>
        Keys.Contains(pair.Key) && pair.Value.Count == 1 && pair.Value[0] is { Length: <= 160 } text && !text.Any(char.IsControl));
}
