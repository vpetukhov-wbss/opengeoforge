using Xunit;

namespace GeoGateway.Api.Tests.Administration.Audit;

internal sealed class AuditDatabaseFactAttribute : FactAttribute
{
    internal const string PasswordFileVariable = "OGF_AUDIT_TEST_PASSWORD_FILE";

    public AuditDatabaseFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(PasswordFileVariable) is null)
        {
            Skip = "The private PostgreSQL audit checks run with the disposable Development stack.";
        }
    }
}
