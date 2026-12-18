using System.Security.Claims;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.AccessControl.Authorization.Rules;

internal sealed class RequiredScopeRule : IValidationRule<LayerAuthorizationInput>
{
    public string ErrorMessage => "The token requires the operation's exact OAuth scope.";

    public bool IsSatisfiedBy(LayerAuthorizationInput value) => HasScope(value.Principal, ScopeFor(value.Resource.Operation));

    internal static string ScopeFor(LayerOperation operation) => operation switch
    {
        LayerOperation.Discover => "ogf.layers.read",
        LayerOperation.Query => "ogf.features.read",
        LayerOperation.Render => "ogf.maps.read",
        LayerOperation.Edit => "ogf.features.write",
        _ => ""
    };

    internal static bool HasScope(ClaimsPrincipal caller, string required) => required.Length != 0 && caller.FindAll("scope")
        .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Contains(required, StringComparer.Ordinal);
}
