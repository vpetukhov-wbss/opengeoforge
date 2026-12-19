using GeoGateway.Api.Features.Wms.Requests;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Wms.Rules;

internal sealed class WmsProtocolRule : IValidationRule<WmsValidationInput>
{
    public string ErrorMessage => "WMS supports SERVICE=WMS, REQUEST=GetMap, VERSION=1.1.1 or 1.3.0, FORMAT=image/png and optional TRANSPARENT=true/false.";
    public bool IsSatisfiedBy(WmsValidationInput value) => value.Parameters is { Service: "WMS", Request: "GetMap", Version: "1.1.1" or "1.3.0", Format: "image/png" } &&
        (value.Parameters.Transparent is null || bool.TryParse(value.Parameters.Transparent, out _));
}
