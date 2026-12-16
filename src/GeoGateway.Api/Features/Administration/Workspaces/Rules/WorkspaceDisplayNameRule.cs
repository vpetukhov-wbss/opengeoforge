using GeoGateway.Api.Validation;
using OpenGeoForge.Contracts.Administration.Workspaces.Models;

namespace GeoGateway.Api.Features.Administration.Workspaces.Rules;

internal sealed class WorkspaceDisplayNameRule : IValidationRule<WorkspaceMetadata>
{
    public string ErrorMessage => "The display name must contain 1 to 120 characters, with at least one non-whitespace character and no control characters.";

    public bool IsSatisfiedBy(WorkspaceMetadata value) =>
        value.DisplayName is { Length: >= 1 and <= WorkspaceMetadata.MaximumDisplayNameLength }
        && !string.IsNullOrWhiteSpace(value.DisplayName) && !value.DisplayName.Any(char.IsControl);
}
