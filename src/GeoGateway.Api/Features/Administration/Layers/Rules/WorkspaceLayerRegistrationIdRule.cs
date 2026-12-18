using GeoGateway.Api.Features.Catalog;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Administration.Layers.Rules;

internal sealed class WorkspaceLayerRegistrationIdRule : IValidationRule<string>
{
    public string ErrorMessage => "The layer ID is reserved by the reference catalogue.";

    public bool IsSatisfiedBy(string value) => !ReferenceLayerIds.All.Contains(value, StringComparer.Ordinal);
}
