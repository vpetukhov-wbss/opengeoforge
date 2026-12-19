using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Administration.Workspaces.Configuration.Rules;

internal sealed class WorkspaceDatabaseSecretRule : IValidationRule<WorkspaceDirectoryOptions>
{
    public string ErrorMessage => "Enabled WorkspaceDirectory requires an absolute, existing credential file of 1 to 256 bytes.";

    public bool IsSatisfiedBy(WorkspaceDirectoryOptions value) => !value.Enabled ||
        (value.PasswordFile is { Length: > 0 } path && Path.IsPathFullyQualified(path) && File.Exists(path) &&
         new FileInfo(path).Length is >= 1 and <= 256);
}
