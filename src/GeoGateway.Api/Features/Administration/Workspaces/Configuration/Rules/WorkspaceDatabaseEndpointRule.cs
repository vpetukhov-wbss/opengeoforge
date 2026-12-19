using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Administration.Workspaces.Configuration.Rules;

internal sealed class WorkspaceDatabaseEndpointRule : IValidationRule<WorkspaceDirectoryOptions>
{
    public string ErrorMessage => "Enabled WorkspaceDirectory requires one database host and a port from 1 to 65535.";

    public bool IsSatisfiedBy(WorkspaceDirectoryOptions value) => !value.Enabled ||
        (!string.IsNullOrWhiteSpace(value.Host) && value.Host.Length <= 253 &&
         !value.Host.Any(character => char.IsWhiteSpace(character) || character is ',' or ';' or '/') &&
         value.Port is >= 1 and <= 65535);
}
