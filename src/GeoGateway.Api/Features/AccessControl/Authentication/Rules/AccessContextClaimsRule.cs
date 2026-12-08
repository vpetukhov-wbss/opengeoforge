using System.Security.Claims;
using GeoGateway.Api.Features.Catalog.Rules;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.AccessControl.Authentication.Rules;

internal sealed class AccessContextClaimsRule : IValidationRule<ClaimsPrincipal>
{
    private static readonly ValidatingRule<string> LayerIds = new(new LayerIdLengthRule(), new LayerIdFormatRule());
    public string ErrorMessage => "Access context claims must be bounded and unambiguous: at most one tenant/client/scope value and at most 64 exact layer grants.";

    public bool IsSatisfiedBy(ClaimsPrincipal value)
    {
        foreach (var name in new[] { "tenant_id", "client_id", "scope" })
        {
            var claims = value.FindAll(name).ToArray();
            var maximum = name == "scope" ? 2048 : 256;
            if (claims.Length > 1 || claims.Any(claim => string.IsNullOrWhiteSpace(claim.Value) || claim.Value.Length > maximum || claim.Value.Any(char.IsControl)))
            {
                return false;
            }
        }
        var layers = value.FindAll("ogf_layer").ToArray();
        return layers.Length <= 64 && layers.All(claim => LayerIds.Validate(claim.Value).Count == 0);
    }
}
