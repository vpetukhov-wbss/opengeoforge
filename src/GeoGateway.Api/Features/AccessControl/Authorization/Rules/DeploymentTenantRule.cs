using System.Security.Claims;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.AccessControl.Authorization.Rules;

internal sealed class DeploymentTenantRule : IValidationRule<LayerAuthorizationInput>
{
    public string ErrorMessage => "The token must belong to this deployment tenant.";
    public bool IsSatisfiedBy(LayerAuthorizationInput value) => Matches(value.Principal, value.Configuration.TenantId);

    internal static bool Matches(ClaimsPrincipal caller, string? tenantId) =>
        string.IsNullOrEmpty(tenantId) || caller.FindFirst("tenant_id")?.Value == tenantId;
}
