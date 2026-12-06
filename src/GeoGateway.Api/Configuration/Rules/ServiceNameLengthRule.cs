using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Configuration.Rules;

internal sealed class ServiceNameLengthRule : IValidationRule<GatewayOptions>
{
    public string ErrorMessage => "Gateway:ServiceName must contain at most 64 characters.";

    public bool IsSatisfiedBy(GatewayOptions value) => (value.ServiceName?.Length ?? 0) <= 64;
}
