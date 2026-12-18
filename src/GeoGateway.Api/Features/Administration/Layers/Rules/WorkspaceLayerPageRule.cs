using GeoGateway.Api.Features.Catalog.Rules;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Administration.Layers.Rules;

internal sealed class WorkspaceLayerPageRule : IValidationRule<WorkspaceLayerPageRequest>
{
    private static readonly ValidatingRule<string> LayerIds = new(new LayerIdLengthRule(), new LayerIdFormatRule());

    public string ErrorMessage => "Use a page size from 1 to 100 and an optional valid layer ID cursor.";

    public bool IsSatisfiedBy(WorkspaceLayerPageRequest value) =>
        value.Size is >= 1 and <= WorkspaceLayerPageRequest.MaximumLimit &&
        (value.After is null || LayerIds.Validate(value.After).Count == 0);
}
