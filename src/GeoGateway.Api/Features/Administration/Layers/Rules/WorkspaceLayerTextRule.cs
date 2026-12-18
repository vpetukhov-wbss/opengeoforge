using GeoGateway.Api.Validation;
using OpenGeoForge.Contracts.Administration.Layers.Models;

namespace GeoGateway.Api.Features.Administration.Layers.Rules;

internal sealed class WorkspaceLayerTextRule : IValidationRule<WorkspaceLayerSettings>
{
    public string ErrorMessage => "Use a non-blank title of up to 120 characters and a description of up to 1000 characters.";

    public bool IsSatisfiedBy(WorkspaceLayerSettings value) =>
        value.Title is { Length: >= 1 and <= 120 } && !string.IsNullOrWhiteSpace(value.Title) && !value.Title.Any(char.IsControl) &&
        value.Description is { Length: <= 1000 } &&
        !value.Description.Any(character => char.IsControl(character) && character is not ('\t' or '\n' or '\r'));
}
