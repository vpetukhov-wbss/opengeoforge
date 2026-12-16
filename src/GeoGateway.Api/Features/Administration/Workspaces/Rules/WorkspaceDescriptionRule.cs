using GeoGateway.Api.Validation;
using OpenGeoForge.Contracts.Administration.Workspaces.Models;

namespace GeoGateway.Api.Features.Administration.Workspaces.Rules;

internal sealed class WorkspaceDescriptionRule : IValidationRule<WorkspaceMetadata>
{
    public string ErrorMessage => "The optional description must contain at most 1000 characters. Tabs and line breaks are supported.";

    public bool IsSatisfiedBy(WorkspaceMetadata value) => value.Description is null ||
        (value.Description.Length <= WorkspaceMetadata.MaximumDescriptionLength &&
         !value.Description.Any(character => char.IsControl(character) && character is not ('\t' or '\n' or '\r')));
}
