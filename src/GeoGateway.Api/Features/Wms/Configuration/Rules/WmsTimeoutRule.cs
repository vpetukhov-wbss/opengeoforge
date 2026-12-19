using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Wms.Configuration.Rules;

internal sealed class WmsTimeoutRule : IValidationRule<WmsOptions>
{
    public string ErrorMessage => "Wms:RenderTimeoutSeconds must be between 1 and 10 seconds.";
    public bool IsSatisfiedBy(WmsOptions value) => value.RenderTimeoutSeconds is >= 1 and <= 10;
}
