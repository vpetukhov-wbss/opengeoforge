using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.AccessControl.Authorization.Rules;

internal sealed class DeploymentTenantRule : IValidationRule<LayerAuthorizationInput>
{
    public string ErrorMessage => "The token must belong to this deployment tenant.";
    public bool IsSatisfiedBy(LayerAuthorizationInput value) => string.IsNullOrEmpty(value.Configuration.TenantId) ||
        value.Principal.FindFirst("tenant_id")?.Value == value.Configuration.TenantId;
}
