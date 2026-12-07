using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.AccessControl.Authorization.Rules;

internal sealed class LayerGrantRule : IValidationRule<LayerAuthorizationInput>
{
    public string ErrorMessage => "An exact layer grant is required for this resource.";
    public bool IsSatisfiedBy(LayerAuthorizationInput value) => value.Resource.LayerId is null ? value.Resource.Operation == LayerOperation.Discover :
        value.Principal.FindAll("ogf_layer").Any(claim => claim.Value == value.Resource.LayerId);
}
