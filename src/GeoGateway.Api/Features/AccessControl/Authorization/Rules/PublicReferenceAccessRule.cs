using GeoGateway.Api.Features.Catalog;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.AccessControl.Authorization.Rules;

internal sealed class PublicReferenceAccessRule(PublishedLayerCatalog catalog) : IValidationRule<LayerAuthorizationInput>
{
    public string ErrorMessage => "Anonymous access is limited to discovery and read operations on the approved reference layers.";

    public bool IsSatisfiedBy(LayerAuthorizationInput value) => !value.Configuration.Enabled && value.Resource.Operation != LayerOperation.Edit &&
        (value.Resource.LayerId is null && value.Resource.Operation == LayerOperation.Discover ||
         value.Resource.LayerId is { } id && (ReferenceLayerIds.All.Contains(id, StringComparer.Ordinal) || catalog.Find(id) is null));
}
