using System.Globalization;
using System.Net.Http.Headers;
using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Features.Administration.Workspaces.Configuration;
using GeoGateway.Api.Tests.AccessControl.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GeoGateway.Api.Tests.Administration.Workspaces;

internal sealed class WorkspaceTestHost(TestTokenIssuer issuer, WebApplicationFactory<Program> application)
{
    internal const string Path = "/api/v1/admin/workspaces";
    internal const string PlatformRead = "ogf.admin.platform.read";
    internal const string PlatformWrite = "ogf.admin.platform.write";
    internal const string WorkspaceRead = "ogf.admin.workspace.read";
    internal const string DirectoryPasswordVariable = "OGF_WORKSPACE_TEST_PASSWORD_FILE";

    internal static string DatabaseHost => Environment.GetEnvironmentVariable("OGF_AUDIT_TEST_HOST") ?? "postgres";
    internal static int DatabasePort => int.Parse(Environment.GetEnvironmentVariable("OGF_AUDIT_TEST_PORT") ?? "5432", CultureInfo.InvariantCulture);

    internal WebApplicationFactory<Program> Secured(bool useDatabase = false, string? allowedOrigin = null) => application.WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Production");
        builder.ConfigureServices(services =>
        {
            services.Configure<AccessControlOptions>(options =>
            {
                options.Enabled = true;
                options.Issuer = TestTokenIssuer.Issuer;
                options.Audience = TestTokenIssuer.Audience;
                options.SigningKeysFile = issuer.PublicKeysPath;
                options.TenantId = "tenant-a";
                options.AllowedOrigins = allowedOrigin is null ? [] : [allowedOrigin];
            });
            if (useDatabase)
            {
                services.Configure<WorkspaceDirectoryOptions>(options =>
                {
                    options.Enabled = true;
                    options.Host = DatabaseHost;
                    options.Port = DatabasePort;
                    options.PasswordFile = Environment.GetEnvironmentVariable(DirectoryPasswordVariable)!;
                    options.UseTls = false;
                });
            }
        });
    });

    internal void Authorize(HttpClient client, TokenRequest token) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create(token));
}
