using System.Net;
using System.Net.Http.Headers;
using GeoGateway.Api.Tests.AccessControl.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace GeoGateway.Api.Tests.AccessControl;

public sealed class AccessLimitsHttpTests(TestTokenIssuer issuer) : IClassFixture<TestTokenIssuer>
{
    [Fact]
    public async Task Caller_rate_is_bounded_and_separate_validated_subjects_have_separate_budgets()
    {
        await using var app = await AccessProbeHost.StartAsync(new()
        {
            Issuer = issuer,
            ConfigureLimits = options => options.RequestsPerMinute = 2
        });
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create());
        using var first = await client.GetAsync("/api/v1/probe/reference-points", CancellationToken.None);
        using var second = await client.GetAsync("/api/v1/probe/reference-points", CancellationToken.None);
        using var third = await client.GetAsync("/api/v1/probe/reference-points", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        await AssertRejected(third);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create(new() { Subject = "another-user" }));
        using var separate = await client.GetAsync("/api/v1/probe/reference-points", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, separate.StatusCode);
        using var health = await client.GetAsync("/health/probe", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Concurrency_rejects_without_queue_and_releases_the_lease(bool perCaller)
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var app = await AccessProbeHost.StartAsync(new()
        {
            Issuer = issuer,
            ConfigureLimits = options =>
            {
                options.ConcurrentQueries = perCaller ? 2 : 1;
                options.ConcurrentQueriesPerCaller = 1;
            },
            Handler = async context =>
            {
                entered.TrySetResult();
                await release.Task.WaitAsync(context.RequestAborted);
            }
        });
        using var firstClient = app.GetTestClient();
        using var secondClient = app.GetTestClient();
        firstClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create());
        secondClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create(new()
        {
            Subject = perCaller ? "test-user" : "another-user"
        }));
        var first = firstClient.GetAsync("/api/v1/probe/reference-points", CancellationToken.None);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            using var rejected = await secondClient.GetAsync("/api/v1/probe/reference-points", CancellationToken.None);
            await AssertRejected(rejected);
        }
        finally
        {
            release.TrySetResult();
            using var completed = await first.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        }
        using var recovered = await secondClient.GetAsync("/api/v1/probe/reference-points", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, recovered.StatusCode);
    }

    [Fact]
    public async Task Global_rate_also_bounds_rotating_valid_subjects()
    {
        await using var app = await AccessProbeHost.StartAsync(new()
        {
            Issuer = issuer,
            ConfigureLimits = options => options.GlobalRequestsPerMinute = 1
        });
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create());
        using var first = await client.GetAsync("/api/v1/probe/reference-points", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create(new() { Subject = "another-user" }));
        using var rejected = await client.GetAsync("/api/v1/probe/reference-points", CancellationToken.None);
        await AssertRejected(rejected);
    }

    [Fact]
    public async Task Request_timeout_cancels_work_returns_safe_504_and_releases_concurrency()
    {
        var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = 0;
        await using var app = await AccessProbeHost.StartAsync(new()
        {
            Issuer = issuer,
            ConfigureLimits = options =>
            {
                options.RequestTimeoutSeconds = 1;
                options.ConcurrentQueries = 1;
                options.ConcurrentQueriesPerCaller = 1;
            },
            Handler = async context =>
            {
                if (Interlocked.Increment(ref requests) > 1) return;
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, context.RequestAborted);
                }
                finally
                {
                    canceled.TrySetResult();
                }
            }
        });
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issuer.Create());
        using var timeout = await client.GetAsync("/api/v1/probe/reference-points", CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(HttpStatusCode.GatewayTimeout, timeout.StatusCode);
        Assert.Equal("application/problem+json", timeout.Content.Headers.ContentType?.MediaType);
        Assert.Contains("request-timeout", await timeout.Content.ReadAsStringAsync(CancellationToken.None));
        await canceled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using var recovered = await client.GetAsync("/api/v1/probe/reference-points", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, recovered.StatusCode);
    }

    private static async Task AssertRejected(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.True(response.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("request-budget-exceeded", await response.Content.ReadAsStringAsync(CancellationToken.None));
    }
}
