using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Wms.Configuration.Rules;

internal sealed class WmsReadinessRule : IValidationRule<WmsOptions>
{
    public string ErrorMessage => "Wms:ReadinessEnabled requires Wms:Enabled.";
    public bool IsSatisfiedBy(WmsOptions value) => !value.ReadinessEnabled || value.Enabled;
}
