using GeoGateway.Api.Features.Wms.Requests;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Wms.Rules;

internal sealed class WmsImageSizeRule : IValidationRule<WmsValidationInput>
{
    public string ErrorMessage => "WIDTH and HEIGHT must each be 1–2048, with at most 1048576 total pixels.";
    public bool IsSatisfiedBy(WmsValidationInput value) => value.Parameters.Width is >= 1 and <= 2048 && value.Parameters.Height is >= 1 and <= 2048 &&
        (long)value.Parameters.Width.Value * value.Parameters.Height.Value <= 1048576;
}
