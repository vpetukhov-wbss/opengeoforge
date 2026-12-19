using GeoGateway.Api.Tests.Administration.Audit;
using Xunit;

namespace GeoGateway.Api.Tests.Administration.Workspaces;

internal sealed class WorkspaceDatabaseFactAttribute : FactAttribute
{
    public WorkspaceDatabaseFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(AuditDatabaseFactAttribute.PasswordFileVariable) is null ||
            Environment.GetEnvironmentVariable(WorkspaceTestHost.DirectoryPasswordVariable) is null)
        {
            Skip = "The workspace directory needs the disposable PostgreSQL stack.";
        }
    }
}
