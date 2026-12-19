using GeoGateway.Api.Features.Wms.Requests;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Wms.Rules;

internal sealed class WmsBoundsRule : IValidationRule<WmsValidationInput>
{
    public string ErrorMessage => "BBOX requires four finite, ordered coordinates in the version/CRS axis order; spans are at most 1 degree or 100000 metres per axis, without wrapping.";
    public bool IsSatisfiedBy(WmsValidationInput value)
    {
        if (value.Bounds is not { } bounds) return false;
        var crs = value.Parameters.Version == "1.1.1" ? value.Parameters.Srs : value.Parameters.Crs;
        var reversed = value.Parameters.Version == "1.3.0" && crs == "EPSG:4326";
        var west = reversed ? bounds.SecondMinimum : bounds.FirstMinimum;
        var south = reversed ? bounds.FirstMinimum : bounds.SecondMinimum;
        var east = reversed ? bounds.SecondMaximum : bounds.FirstMaximum;
        var north = reversed ? bounds.FirstMaximum : bounds.SecondMaximum;
        var horizontal = crs == "EPSG:3857" ? 20037508.342789244 : 180;
        var vertical = crs == "EPSG:3857" ? 20037508.342789244 : 90;
        var maximumSpan = crs == "EPSG:3857" ? 100000 : 1;
        return double.IsFinite(west) && double.IsFinite(south) && double.IsFinite(east) && double.IsFinite(north) &&
            west >= -horizontal && east <= horizontal && south >= -vertical && north <= vertical && west < east && south < north &&
            east - west <= maximumSpan && north - south <= maximumSpan;
    }
}
