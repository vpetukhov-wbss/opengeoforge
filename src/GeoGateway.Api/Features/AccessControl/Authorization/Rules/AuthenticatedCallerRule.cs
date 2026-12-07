using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.AccessControl.Authorization.Rules;

internal sealed class AuthenticatedCallerRule : IValidationRule<LayerAuthorizationInput>
{
    public string ErrorMessage => "An authenticated caller is required.";
    public bool IsSatisfiedBy(LayerAuthorizationInput value) => value.Principal.Identity?.IsAuthenticated == true;
}
