using GeoGateway.Api.Validation;
using OpenGeoForge.Contracts.Administration.Layers.Models;

namespace GeoGateway.Api.Features.Administration.Layers.Rules;

internal sealed class WorkspaceLayerPresentationRule : IValidationRule<WorkspaceLayerSettings>
{
    public string ErrorMessage => "The presentation requires a #RRGGBB color and opacity from 0 to 1.";

    public bool IsSatisfiedBy(WorkspaceLayerSettings value) =>
        value.Color is { Length: 7 } color && color[0] == '#' && color.Skip(1).All(Uri.IsHexDigit) &&
        value.Opacity is >= 0 and <= 1;
}
