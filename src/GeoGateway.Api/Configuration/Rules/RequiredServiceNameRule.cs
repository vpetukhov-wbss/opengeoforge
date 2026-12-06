using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Configuration.Rules;

internal sealed class RequiredServiceNameRule : IValidationRule<GatewayOptions>
{
    public string ErrorMessage => "Gateway:ServiceName is required and cannot be whitespace.";

    public bool IsSatisfiedBy(GatewayOptions value) => !string.IsNullOrWhiteSpace(value.ServiceName);
}
