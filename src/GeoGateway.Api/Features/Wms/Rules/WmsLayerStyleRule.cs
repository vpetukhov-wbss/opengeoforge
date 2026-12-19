using GeoGateway.Api.Features.Wms.Publication;
using GeoGateway.Api.Features.Wms.Requests;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Wms.Rules;

internal sealed class WmsLayerStyleRule : IValidationRule<WmsValidationInput>
{
    public string ErrorMessage => "LAYERS must name one published reference layer; STYLES must be empty/default or that same public layer ID.";
    public bool IsSatisfiedBy(WmsValidationInput value) => ReferenceWmsLayers.Find(value.Parameters.Layers) is not null &&
        (string.IsNullOrEmpty(value.Parameters.Styles) || value.Parameters.Styles == value.Parameters.Layers);
}
