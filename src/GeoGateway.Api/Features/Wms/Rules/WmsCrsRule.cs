using GeoGateway.Api.Features.Wms.Requests;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Wms.Rules;

internal sealed class WmsCrsRule : IValidationRule<WmsValidationInput>
{
    public string ErrorMessage => "Use SRS for 1.1.1 or CRS for 1.3.0, never both; supported values are EPSG:4326 and EPSG:3857.";
    public bool IsSatisfiedBy(WmsValidationInput value) => value.Parameters.Version == "1.1.1"
        ? value.Parameters.Crs is null && value.Parameters.Srs is "EPSG:4326" or "EPSG:3857"
        : value.Parameters.Srs is null && value.Parameters.Crs is "EPSG:4326" or "EPSG:3857";
}
