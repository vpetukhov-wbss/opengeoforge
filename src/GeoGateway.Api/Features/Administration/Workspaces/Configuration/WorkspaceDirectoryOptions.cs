namespace GeoGateway.Api.Features.Administration.Workspaces.Configuration;

internal sealed class WorkspaceDirectoryOptions
{
    internal const string SectionName = "WorkspaceDirectory";
    public bool Enabled { get; set; }
    public string Host { get; set; } = "";
    public int Port { get; set; } = 5432;
    public string PasswordFile { get; set; } = "";
    public string AuditReaderPasswordFile { get; set; } = "";
    public bool UseTls { get; set; } = true;
}
