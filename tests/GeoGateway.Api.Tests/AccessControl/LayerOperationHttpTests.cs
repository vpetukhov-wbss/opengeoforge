using System.Net;
using System.Net.Http.Headers;
using GeoGateway.Api.Tests.AccessControl.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace GeoGateway.Api.Tests.AccessControl;

public sealed class LayerOperationHttpTests(TestTokenIssuer issuer) : IClassFixture<TestTokenIssuer>
{
    [Theory]
    [MemberData(nameof(Operations))]
    public async Task Map_operation_uses_the_same_exact_layer_and_tenant_policy(OperationCase scenario)
    {
        await using var app = await AccessProbeHost.StartAsync(new() { Issuer = issuer });
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create(new()
        {
            Scope = scenario.Scope,
            Tenant = scenario.Tenant
        }));
        using var response = await client.GetAsync("/maps/probe/" + scenario.Layer, CancellationToken.None);
        Assert.Equal(scenario.Status, response.StatusCode);
    }

    public static TheoryData<OperationCase> Operations => new()
    {
        new() { Scope = "ogf.features.read", Layer = "reference-points", Tenant = "tenant-a", Status = HttpStatusCode.Forbidden },
        new() { Scope = "ogf.maps.read", Layer = "reference-points", Tenant = "tenant-a", Status = HttpStatusCode.OK },
        new() { Scope = "ogf.maps.read", Layer = "reference-lines", Tenant = "tenant-a", Status = HttpStatusCode.Forbidden },
        new() { Scope = "ogf.maps.read", Layer = "reference-points", Tenant = "tenant-b", Status = HttpStatusCode.Forbidden }
    };

    [Fact]
    public async Task Unannotated_application_route_fails_closed_but_missing_routes_and_method_errors_remain_standard()
    {
        await using var app = await AccessProbeHost.StartAsync(new() { Issuer = issuer });
        using var client = app.GetTestClient();
        using var anonymous = await client.GetAsync("/api/v1/unscoped", CancellationToken.None);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create());
        using var denied = await client.GetAsync("/api/v1/unscoped", CancellationToken.None);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var missing = await client.GetAsync("/api/v1/missing", CancellationToken.None);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var method = await client.PostAsync("/api/v1/probe/reference-points", null, CancellationToken.None);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, method.StatusCode);
    }
}
