using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Administration.Workspaces.Configuration.Rules;

internal sealed class WorkspaceAuditSecretRule : IValidationRule<WorkspaceDirectoryOptions>
{
    public string ErrorMessage => "The optional audit reader requires a distinct absolute credential file of 1 to 256 bytes.";

    public bool IsSatisfiedBy(WorkspaceDirectoryOptions value) => string.IsNullOrEmpty(value.AuditReaderPasswordFile) ||
        (value.Enabled && Path.IsPathFullyQualified(value.PasswordFile) && Path.IsPathFullyQualified(value.AuditReaderPasswordFile) && File.Exists(value.AuditReaderPasswordFile) &&
         !string.Equals(Path.GetFullPath(value.AuditReaderPasswordFile), Path.GetFullPath(value.PasswordFile), StringComparison.Ordinal) &&
         new FileInfo(value.AuditReaderPasswordFile).Length is >= 1 and <= 256);
}
