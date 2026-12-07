using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Tests.AccessControl.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using OpenGeoForge.Contracts.Catalog.Responses;
using Xunit;

namespace GeoGateway.Api.Tests.AccessControl;

public sealed class AccessControlHttpTests(TestTokenIssuer issuer, WebApplicationFactory<Program> application)
    : IClassFixture<TestTokenIssuer>, IClassFixture<WebApplicationFactory<Program>>
{
    [Theory]
    [InlineData("/api/v1/layers")]
    [InlineData("/api/v1/layers/reference-points")]
    [InlineData("/api/v1/features/reference-points?bbox=23,42,24,43")]
    [InlineData("/api/v1/features/reference-points/00000000-0000-4000-8000-000000000001")]
    [InlineData("/api/v1/identify/reference-points?bbox=23,42,24,43&longitude=23.5&latitude=42.5&radiusMeters=100")]
    public async Task Missing_tokens_are_challenged_before_application_data_access(string path)
    {
        await using var secured = Secured();
        using var client = secured.CreateClient();
        using var response = await client.GetAsync(path, CancellationToken.None);
        await AssertProblem(response, HttpStatusCode.Unauthorized);
        Assert.Equal("Bearer", response.Headers.WwwAuthenticate.Single().Scheme);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task User_and_service_tokens_see_only_granted_layers(bool service)
    {
        await using var secured = Secured();
        using var client = secured.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create(new TokenRequest
        {
            Subject = service ? "test-service" : "test-user",
            ClientId = service ? "service-client" : null
        }));
        var list = await client.GetFromJsonAsync<LayerListResponse>("/api/v1/layers", CancellationToken.None);
        Assert.NotNull(list);
        Assert.Equal("reference-points", Assert.Single(list.Layers).Id);
        Assert.False(list.Layers[0].Permissions.Query); // Data delivery is disabled in this host.
        using var denied = await client.GetAsync("/api/v1/layers/reference-lines", CancellationToken.None);
        await AssertProblem(denied, HttpStatusCode.Forbidden);
        using var allowed = await client.GetAsync("/api/v1/features/reference-points?bbox=23,42,24,43", CancellationToken.None);
        await AssertProblem(allowed, HttpStatusCode.ServiceUnavailable); // Passed auth; no fake DB feature response.
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Invalid_signature_issuer_audience_lifetime_type_and_subject_are_rejected(bool service)
    {
        await using var secured = Secured();
        using var client = secured.CreateClient();
        using var untrusted = RSA.Create(2048);
        var cases = new TokenRequest[]
        {
            new() { SigningKey = new RsaSecurityKey(untrusted) { KeyId = "test-key" } },
            new() { Audience = "another-api" }, new() { Issuer = "https://untrusted.example.invalid" },
            new() { Expires = DateTime.UtcNow.AddMinutes(-2) }, new() { NotBefore = DateTime.UtcNow.AddMinutes(2) },
            new() { OmitExpiration = true }, new() { Subject = null }, new() { Subject = " " },
            new() { TokenType = "refresh+jwt" }, new() { Layers = ["*"] },
            new() { SigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(new string('s', 64))), Algorithm = SecurityAlgorithms.HmacSha256 }
        };
        foreach (var request in cases)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create(request with
            {
                ClientId = service ? "service-client" : null
            }));
            using var response = await client.GetAsync("/api/v1/layers", CancellationToken.None);
            await AssertProblem(response, HttpStatusCode.Unauthorized);
        }
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-token");
        using var malformed = await client.GetAsync("/api/v1/layers", CancellationToken.None);
        await AssertProblem(malformed, HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("tenant-b")]
    [InlineData(null)]
    public async Task Tenant_claim_is_required_for_this_deployment_and_cannot_be_overridden(string? tenant)
    {
        await using var secured = Secured();
        using var client = secured.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create(new TokenRequest { Tenant = tenant }));
        client.DefaultRequestHeaders.Add("X-Tenant-Id", "tenant-a");
        using var response = await client.GetAsync("/api/v1/layers", CancellationToken.None);
        await AssertProblem(response, HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("ogf.layers.read", "/api/v1/features/reference-points?bbox=23,42,24,43")]
    [InlineData("ogf.features.read", "/api/v1/layers")]
    [InlineData("admin", "/api/v1/layers")]
    public async Task Scope_and_layer_grants_are_independent_and_roles_do_not_bypass_them(string scope, string path)
    {
        await using var secured = Secured();
        using var client = secured.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create(new TokenRequest
        {
            Scope = scope,
            ExtraClaims = new() { ["role"] = "admin" }
        }));
        using var response = await client.GetAsync(path, CancellationToken.None);
        await AssertProblem(response, HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("/api/v1/features/reference-lines?bbox=23,42,24,43")]
    [InlineData("/api/v1/features/reference-lines/00000000-0000-4000-8000-000000000002")]
    [InlineData("/api/v1/identify/reference-lines?bbox=23,42,24,43&longitude=23.5&latitude=42.5&radiusMeters=100")]
    public async Task Alternate_feature_routes_do_not_bypass_exact_layer_grants(string path)
    {
        await using var secured = Secured();
        using var client = secured.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create());
        using var response = await client.GetAsync(path, CancellationToken.None);
        await AssertProblem(response, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Valid_scope_without_granted_layers_returns_an_empty_catalogue()
    {
        await using var secured = Secured();
        using var client = secured.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create(new TokenRequest { Layers = [] }));
        var list = await client.GetFromJsonAsync<LayerListResponse>("/api/v1/layers", CancellationToken.None);
        Assert.NotNull(list);
        Assert.Empty(list.Layers);
    }

    [Fact]
    public async Task OIDC_discovery_and_JWKS_use_the_real_signature_validation_pipeline()
    {
        var discovery = new DiscoveryHandler(issuer.PublicKeysJson);
        await using var secured = Secured().WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.Configure<AccessControlOptions>(options => { options.Authority = TestTokenIssuer.Issuer; options.SigningKeysFile = ""; });
            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                options.Backchannel = new HttpClient(discovery) { Timeout = TimeSpan.FromSeconds(5) });
        }));
        using var client = secured.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create());
        using var response = await client.GetAsync("/api/v1/layers", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, discovery.Requests);
    }

    [Fact]
    public async Task Discovery_does_not_allow_a_cryptographically_valid_but_weak_RSA_key()
    {
        using var rsa = RSA.Create(1024);
        var key = rsa.ExportParameters(false);
        var publicKeys = JsonSerializer.Serialize(new
        {
            keys = new[] { new { kty = "RSA", kid = "test-key", n = Base64UrlEncoder.Encode(key.Modulus!), e = Base64UrlEncoder.Encode(key.Exponent!) } }
        });
        var discovery = new DiscoveryHandler(publicKeys);
        await using var secured = Secured().WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.Configure<AccessControlOptions>(options => { options.Authority = TestTokenIssuer.Issuer; options.SigningKeysFile = ""; });
            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                options.Backchannel = new HttpClient(discovery) { Timeout = TimeSpan.FromSeconds(5) });
        }));
        using var client = secured.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create(new()
        {
            SigningKey = new RsaSecurityKey(rsa) { KeyId = "test-key" }
        }));
        using var response = await client.GetAsync("/api/v1/layers", CancellationToken.None);
        await AssertProblem(response, HttpStatusCode.Unauthorized);
        Assert.Equal(2, discovery.Requests);
    }

    [Fact]
    public async Task Explicit_CORS_origins_do_not_allow_cookies_or_untrusted_origins()
    {
        await using var secured = Secured();
        using var client = secured.CreateClient();
        foreach (var origin in new[] { "https://client.example.invalid", "https://untrusted.example.invalid" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/layers");
            request.Headers.Add("Origin", origin);
            request.Headers.Add("Access-Control-Request-Method", "GET");
            request.Headers.Add("Access-Control-Request-Headers", "authorization");
            using var response = await client.SendAsync(request, CancellationToken.None);
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(origin == "https://client.example.invalid", response.Headers.Contains("Access-Control-Allow-Origin"));
            Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
        }
    }

    private WebApplicationFactory<Program> Secured() => application.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        services.Configure<AccessControlOptions>(options =>
        {
            options.Enabled = true;
            options.Issuer = TestTokenIssuer.Issuer;
            options.Audience = TestTokenIssuer.Audience;
            options.SigningKeysFile = issuer.PublicKeysPath;
            options.TenantId = "tenant-a";
            options.AllowedOrigins = ["https://client.example.invalid"];
        })));

    [Fact]
    public async Task Secured_deployment_publishes_bearer_contract_without_exposing_identity_configuration()
    {
        await using var secured = Secured();
        using var client = secured.CreateClient();
        using var response = await client.GetAsync("/openapi/v1.json", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync(CancellationToken.None);
        using var document = JsonDocument.Parse(content);
        Assert.True(document.RootElement.GetProperty("security")[0].TryGetProperty("Bearer", out _));
        Assert.DoesNotContain(TestTokenIssuer.Issuer, content);
        Assert.DoesNotContain(issuer.PublicKeysPath, content);
    }

    private static async Task AssertProblem(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var content = await response.Content.ReadAsStringAsync(CancellationToken.None);
        Assert.DoesNotContain("IDX", content);
        Assert.DoesNotContain(TestTokenIssuer.Issuer, content);
        Assert.DoesNotContain("tenant-a", content);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(CancellationToken.None);
        Assert.NotNull(problem);
        Assert.True(problem.Extensions.ContainsKey("traceId"));
    }
}
