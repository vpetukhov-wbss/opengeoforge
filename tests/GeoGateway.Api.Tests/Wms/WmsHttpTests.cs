using System.Net;
using System.Net.Http.Headers;
using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Features.Wms.Configuration;
using GeoGateway.Api.Features.Wms.Rendering;
using GeoGateway.Api.Tests.AccessControl.Infrastructure;
using GeoGateway.Api.Tests.Wms.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace GeoGateway.Api.Tests.Wms;

public sealed class WmsHttpTests(WebApplicationFactory<Program> application, TestTokenIssuer issuer)
    : IClassFixture<WebApplicationFactory<Program>>, IClassFixture<TestTokenIssuer>
{
    [Fact]
    public async Task Default_profile_keeps_rendering_disabled_and_private_routes_unmapped()
    {
        using var client = application.CreateClient();
        using var disabled = await client.GetAsync(WmsFixture.Path, CancellationToken.None);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, disabled.StatusCode);
        using var privateRoute = await client.GetAsync("/geoserver/rest/workspaces", CancellationToken.None);
        Assert.Equal(HttpStatusCode.NotFound, privateRoute.StatusCode);
        using var post = await client.PostAsync("/maps/wms", null, CancellationToken.None);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, post.StatusCode);
    }

    [Fact]
    public async Task Approved_request_is_rebuilt_from_constants_without_forwarding_credentials_or_private_headers()
    {
        Uri? actual = null;
        var calls = 0;
        var transport = new RendererTransport((request, _) =>
        {
            calls++;
            actual = request.RequestUri;
            Assert.Null(request.Headers.Authorization);
            Assert.False(request.Headers.Contains("Cookie"));
            Assert.False(request.Headers.Contains("X-Tenant-Id"));
            var response = WmsFixture.Image();
            response.Headers.Add("Set-Cookie", "upstream-secret=value");
            response.Headers.Add("X-Private-Server", "must-not-escape");
            response.Headers.CacheControl = new CacheControlHeaderValue { Public = true, MaxAge = TimeSpan.FromDays(1) };
            return Task.FromResult(response);
        });
        await using var hosted = Hosted(transport);
        using var client = hosted.CreateClient();
        client.DefaultRequestHeaders.Add("Cookie", "incoming-secret=value");
        client.DefaultRequestHeaders.Add("X-Tenant-Id", "spoofed");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid-public-reference-token");
        using var response = await client.GetAsync(WmsFixture.Path, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(WmsFixture.Png, await response.Content.ReadAsByteArrayAsync(CancellationToken.None));
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Contains("nosniff", response.Headers.GetValues("X-Content-Type-Options"));
        Assert.False(response.Headers.Contains("Set-Cookie"));
        Assert.False(response.Headers.Contains("X-Private-Server"));
        Assert.Equal(1, calls);
        Assert.NotNull(actual);
        Assert.Equal("renderer.example.invalid", actual.Host);
        Assert.Equal("/geoserver/reference/wms", actual.AbsolutePath);
        var query = QueryHelpers.ParseQuery(actual.Query);
        Assert.Equal("reference_points", query["LAYERS"].ToString());
        Assert.Equal("reference_points", query["STYLES"].ToString());
        Assert.Equal("42.69,23.31,42.71,23.33", query["BBOX"].ToString());
        Assert.Equal("FALSE", query["TILED"].ToString());
        Assert.Equal("XML", query["EXCEPTIONS"].ToString());
    }

    [Theory]
    [InlineData("VERSION", "1.0.0")]
    [InlineData("SERVICE", "WFS")]
    [InlineData("REQUEST", "GetCapabilities")]
    [InlineData("REQUEST", "Transaction")]
    [InlineData("LAYERS", "reference:reference_points")]
    [InlineData("LAYERS", "unknown")]
    [InlineData("LAYERS", "reference-points,reference-lines")]
    [InlineData("STYLES", "reference-lines")]
    [InlineData("STYLES", "https://untrusted.invalid/style.sld")]
    [InlineData("CRS", "EPSG:27700")]
    [InlineData("SRS", "EPSG:4326")]
    [InlineData("WIDTH", "0")]
    [InlineData("WIDTH", "2049")]
    [InlineData("WIDTH", "2147483648")]
    [InlineData("HEIGHT", "NaN")]
    [InlineData("FORMAT", "image/svg+xml")]
    [InlineData("TRANSPARENT", "invalid")]
    [InlineData("BBOX", "NaN,23,43,24")]
    [InlineData("BBOX", "42,23,44,24")]
    [InlineData("BBOX", "42,23,41,24")]
    [InlineData("BBOX", "91,23,92,24")]
    [InlineData("BBOX", "42,179,43,-179")]
    [InlineData("CQL_FILTER", "INCLUDE")]
    [InlineData("SLD", "https://untrusted.invalid/style.sld")]
    [InlineData("url", "http://169.254.169.254/")]
    [InlineData("TILED", "true")]
    public async Task Invalid_or_unbounded_requests_never_reach_the_renderer(string key, string value)
    {
        var calls = 0;
        await using var hosted = Hosted(new RendererTransport((_, _) => { calls++; return Task.FromResult(WmsFixture.Image()); }));
        using var client = hosted.CreateClient();
        using var response = await client.GetAsync(WmsFixture.Change(key, value), CancellationToken.None);
        await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task Total_pixels_and_duplicate_parameters_are_bounded()
    {
        await using var hosted = Hosted(new RendererTransport((_, _) => throw new InvalidOperationException("Must not render.")));
        using var client = hosted.CreateClient();
        using var pixels = await client.GetAsync(WmsFixture.Change("WIDTH", "2048").Replace("HEIGHT=1", "HEIGHT=2048", StringComparison.OrdinalIgnoreCase), CancellationToken.None);
        await AssertProblem(pixels, HttpStatusCode.BadRequest);
        using var duplicate = await client.GetAsync(WmsFixture.Path + "&width=2", CancellationToken.None);
        await AssertProblem(duplicate, HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Missing_or_ambiguous_layer_values_cannot_select_an_authorized_resource(bool secured)
    {
        await using var hosted = Hosted(new RendererTransport((_, _) => throw new InvalidOperationException("Must not render.")), secured: secured);
        using var client = hosted.CreateClient();
        if (secured) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create(new()
        {
            Scope = "ogf.maps.read",
            Layers = ["reference-points"],
            Tenant = "tenant-a"
        }));
        var expected = secured ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized;
        using var missing = await client.GetAsync(WmsFixture.Path.Replace("&LAYERS=reference-points", "", StringComparison.Ordinal), CancellationToken.None);
        await AssertProblem(missing, expected);
        using var duplicate = await client.GetAsync(WmsFixture.Path + "&layers=reference-lines", CancellationToken.None);
        await AssertProblem(duplicate, expected);
    }

    [Theory]
    [MemberData(nameof(AccessCases))]
    public Task Render_scope_layer_and_tenant_are_independent(WmsAccessCase scenario) => VerifyAccess(scenario);

    public static TheoryData<WmsAccessCase> AccessCases => new()
    {
        new() { Scope = "ogf.maps.read", Layer = "reference-points", Tenant = "tenant-a", Expected = HttpStatusCode.OK },
        new() { Scope = "ogf.features.read", Layer = "reference-points", Tenant = "tenant-a", Expected = HttpStatusCode.Forbidden },
        new() { Scope = "ogf.maps.read", Layer = "reference-lines", Tenant = "tenant-a", Expected = HttpStatusCode.Forbidden },
        new() { Scope = "ogf.maps.read", Layer = "reference-points", Tenant = "tenant-b", Expected = HttpStatusCode.Forbidden }
    };

    private async Task VerifyAccess(WmsAccessCase scenario)
    {
        var calls = 0;
        await using var hosted = Hosted(new RendererTransport((_, _) => { calls++; return Task.FromResult(WmsFixture.Image()); }), secured: true);
        using var client = hosted.CreateClient();
        using var missing = await client.GetAsync(WmsFixture.Path, CancellationToken.None);
        await AssertProblem(missing, HttpStatusCode.Unauthorized);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create(new()
        {
            Scope = scenario.Scope,
            Layers = [scenario.Layer],
            Tenant = scenario.Tenant
        }));
        using var response = await client.GetAsync(WmsFixture.Path, CancellationToken.None);
        Assert.Equal(scenario.Expected, response.StatusCode);
        Assert.Equal(scenario.Expected == HttpStatusCode.OK ? 1 : 0, calls);
    }

    [Theory]
    [InlineData("status")]
    [InlineData("redirect")]
    [InlineData("xml")]
    [InlineData("oversize")]
    [InlineData("truncated")]
    [InlineData("dimensions")]
    public async Task Downstream_failures_are_safe_bounded_502s(string failure)
    {
        await using var hosted = Hosted(new RendererTransport((_, _) =>
        {
            var response = WmsFixture.Image();
            if (failure == "status") response.StatusCode = HttpStatusCode.InternalServerError;
            if (failure == "redirect") { response.StatusCode = HttpStatusCode.Redirect; response.Headers.Location = new Uri("http://169.254.169.254/"); }
            if (failure == "xml") response.Content = new StringContent("<ServiceException>private backend diagnostic</ServiceException>");
            if (failure == "oversize") response.Content.Headers.ContentLength = WmsRenderer.MaximumResponseBytes + 1;
            if (failure == "truncated") response.Content = new ByteArrayContent(WmsFixture.Png[..35]);
            if (failure == "dimensions") { var bytes = WmsFixture.Png.ToArray(); bytes[19] = 2; response.Content = new ByteArrayContent(bytes); }
            if (failure is "truncated" or "dimensions") response.Content.Headers.ContentType = new("image/png");
            return Task.FromResult(response);
        }));
        using var client = hosted.CreateClient();
        using var result = await client.GetAsync(WmsFixture.Path, CancellationToken.None);
        await AssertProblem(result, HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task Render_deadline_cancels_the_upstream_and_returns_504()
    {
        var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var hosted = Hosted(new RendererTransport(async (_, token) =>
        {
            try { await Task.Delay(Timeout.InfiniteTimeSpan, token); }
            finally { canceled.TrySetResult(); }
            return WmsFixture.Image();
        })).WithWebHostBuilder(builder => builder.ConfigureServices(services => services.Configure<WmsOptions>(options => options.RenderTimeoutSeconds = 1)));
        using var client = hosted.CreateClient();
        using var response = await client.GetAsync(WmsFixture.Path, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
        await AssertProblem(response, HttpStatusCode.GatewayTimeout);
        await canceled.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    private WebApplicationFactory<Program> Hosted(RendererTransport transport, bool secured = false) => application.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
    {
        services.Configure<WmsOptions>(options => { options.Enabled = true; options.Origin = "https://renderer.example.invalid"; });
        services.AddHttpClient<WmsRenderer>().ConfigurePrimaryHttpMessageHandler(() => transport);
        if (secured) services.Configure<AccessControlOptions>(options =>
        {
            options.Enabled = true;
            options.Issuer = TestTokenIssuer.Issuer;
            options.Audience = TestTokenIssuer.Audience;
            options.SigningKeysFile = issuer.PublicKeysPath;
            options.TenantId = "tenant-a";
        });
    }));

    [Fact]
    public async Task Unknown_length_response_is_bounded_even_without_Content_Length()
    {
        await using var hosted = Hosted(new RendererTransport((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(new NonSeekableStream(new MemoryStream(new byte[WmsRenderer.MaximumResponseBytes + 1])))
            };
            response.Content.Headers.ContentType = new("image/png");
            Assert.Null(response.Content.Headers.ContentLength);
            return Task.FromResult(response);
        }));
        using var client = hosted.CreateClient();
        using var response = await client.GetAsync(WmsFixture.Path, CancellationToken.None);
        await AssertProblem(response, HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task Caller_cancellation_reaches_body_IO_and_disposes_the_response_stream()
    {
        var body = new BlockingBodyStream();
        var calls = 0;
        await using var hosted = Hosted(new RendererTransport((_, _) =>
        {
            if (Interlocked.Increment(ref calls) > 1) return Task.FromResult(WmsFixture.Image());
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(body) };
            response.Content.Headers.ContentType = new("image/png");
            return Task.FromResult(response);
        }));
        using var client = hosted.CreateClient();
        using var cancellation = new CancellationTokenSource();
        var pending = client.GetAsync(WmsFixture.Path, cancellation.Token);
        try { await body.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); }
        finally { cancellation.Cancel(); }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        await body.Canceled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await body.Disposed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using var recovered = await client.GetAsync(WmsFixture.Path, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, recovered.StatusCode);
    }

    [Fact]
    public async Task Real_socket_transport_does_not_follow_redirects_or_reuse_upstream_cookies()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        await using var renderer = builder.Build();
        var redirected = 0;
        var mode = 0;
        renderer.MapGet("/geoserver/reference/wms", async (HttpContext context) =>
        {
            Assert.False(context.Request.Headers.ContainsKey("Cookie"));
            Assert.False(context.Request.Headers.ContainsKey("Authorization"));
            if (Volatile.Read(ref mode) == 1) { context.Response.Redirect("/redirect-target"); return; }
            context.Response.Headers.SetCookie = "private-renderer-cookie=secret; Path=/";
            context.Response.ContentType = "image/png";
            await context.Response.Body.WriteAsync(WmsFixture.Png, context.RequestAborted);
        });
        renderer.MapGet("/redirect-target", () => { Interlocked.Increment(ref redirected); return TypedResults.Ok(); });
        await renderer.StartAsync(CancellationToken.None);
        await using var gateway = application.WithWebHostBuilder(web => web.ConfigureServices(services => services.Configure<WmsOptions>(options =>
        {
            options.Enabled = true;
            options.Origin = renderer.Urls.Single();
            options.AllowInsecureHttp = true;
        })));
        using var client = gateway.CreateClient();
        client.DefaultRequestHeaders.Add("Cookie", "incoming-cookie=secret");
        for (var index = 0; index < 2; index++)
        {
            using var image = await client.GetAsync(WmsFixture.Path, CancellationToken.None);
            Assert.Equal(HttpStatusCode.OK, image.StatusCode);
            Assert.False(image.Headers.Contains("Set-Cookie"));
        }
        Interlocked.Exchange(ref mode, 1);
        using var redirect = await client.GetAsync(WmsFixture.Path, CancellationToken.None);
        await AssertProblem(redirect, HttpStatusCode.BadGateway);
        Assert.Equal(0, redirected);
    }

    private static async Task AssertProblem(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var body = await response.Content.ReadAsStringAsync(CancellationToken.None);
        Assert.DoesNotContain("renderer.example.invalid", body);
        Assert.DoesNotContain("private backend", body);
        Assert.DoesNotContain("169.254.169.254", body);
        Assert.Contains("traceId", body);
    }
}
