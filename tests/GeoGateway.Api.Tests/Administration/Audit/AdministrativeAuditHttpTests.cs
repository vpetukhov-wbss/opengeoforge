using System.Net;
using GeoGateway.Api.Tests.AccessControl.Infrastructure;
using GeoGateway.Api.Tests.Administration.Workspaces;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace GeoGateway.Api.Tests.Administration.Audit;

public sealed class AdministrativeAuditHttpTests(TestTokenIssuer issuer, WebApplicationFactory<Program> application)
    : IClassFixture<TestTokenIssuer>, IClassFixture<WebApplicationFactory<Program>>
{
    private const string Platform = "/api/v1/admin/audit";
    private const string Workspace = "/api/v1/admin/workspaces/53272910-3171-41b6-9e97-4c2512695849/audit";
    private readonly WorkspaceTestHost fixture = new(issuer, application);

    [Theory]
    [InlineData(Platform, WorkspaceTestHost.PlatformWrite)]
    [InlineData(Platform, WorkspaceTestHost.WorkspaceRead)]
    [InlineData(Workspace, WorkspaceTestHost.PlatformRead)]
    [InlineData(Workspace, "ogf.admin.workspace.write")]
    public async Task Audit_requires_exact_read_scope(string path, string scope)
    {
        await using var host = fixture.Secured();
        using var client = host.CreateClient();
        using var anonymous = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        fixture.Authorize(client, new TokenRequest { Scope = scope });
        using var denied = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.True(denied.Headers.CacheControl?.NoStore);
    }

    [Theory]
    [InlineData("?limit=0", HttpStatusCode.BadRequest)]
    [InlineData("?limit=101", HttpStatusCode.BadRequest)]
    [InlineData("?before=0", HttpStatusCode.BadRequest)]
    [InlineData("?before=9223372036854775808", HttpStatusCode.BadRequest)]
    [InlineData("?before=9223372036854775807", HttpStatusCode.ServiceUnavailable)]
    public async Task Audit_pages_validate_decimal_cursor_and_report_disabled_storage(string query, HttpStatusCode status)
    {
        await using var host = fixture.Secured();
        using var client = host.CreateClient();
        fixture.Authorize(client, new TokenRequest { Scope = WorkspaceTestHost.PlatformRead });
        using var response = await client.GetAsync(Platform + query);
        Assert.Equal(status, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }
}
