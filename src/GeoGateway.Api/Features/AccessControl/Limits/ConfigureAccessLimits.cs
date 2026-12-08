using System.Globalization;
using System.Threading.RateLimiting;
using GeoGateway.Api.Features.AccessControl.Authorization;
using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Features.AccessControl.Http;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace GeoGateway.Api.Features.AccessControl.Limits;

internal sealed class ConfigureAccessLimits(IOptions<AccessLimitsOptions> configuration, ILogger<ConfigureAccessLimits> logger)
    : IConfigureOptions<RateLimiterOptions>, IConfigureOptions<RequestTimeoutOptions>, IDisposable
{
    internal const string TimeoutPolicy = "ApplicationRequest";
    private readonly List<PartitionedRateLimiter<HttpContext>> ownedLimiters = [];

    public void Configure(RateLimiterOptions options)
    {
        var limits = configuration.Value;
        logger.LogInformation("Gateway admission budgets: caller {CallerRate}/min, global {GlobalRate}/min.", limits.RequestsPerMinute, limits.GlobalRequestsPerMinute);
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        PartitionedRateLimiter<HttpContext>[] partitions = [
            PartitionedRateLimiter.Create<HttpContext, string>(context => IsApplication(context)
                ? RateLimitPartition.GetTokenBucketLimiter("application", _ => Bucket(limits.GlobalRequestsPerMinute))
                : RateLimitPartition.GetNoLimiter("public")),
            PartitionedRateLimiter.Create<HttpContext, CallerPartition>(context => IsApplication(context)
                ? RateLimitPartition.GetTokenBucketLimiter(Caller(context), _ => CallerBucket(limits.RequestsPerMinute))
                : RateLimitPartition.GetNoLimiter(default(CallerPartition))),
            PartitionedRateLimiter.Create<HttpContext, string>(context => IsApplication(context)
                ? RateLimitPartition.GetConcurrencyLimiter("application", _ => Concurrent(limits.ConcurrentRequests))
                : RateLimitPartition.GetNoLimiter("public")),
            PartitionedRateLimiter.Create<HttpContext, string>(context => IsExpensive(context)
                ? RateLimitPartition.GetConcurrencyLimiter("queries", _ => Concurrent(limits.ConcurrentQueries))
                : RateLimitPartition.GetNoLimiter("metadata")),
            PartitionedRateLimiter.Create<HttpContext, CallerPartition>(context => IsExpensive(context)
                ? RateLimitPartition.GetConcurrencyLimiter(Caller(context), _ => Concurrent(limits.ConcurrentQueriesPerCaller))
                : RateLimitPartition.GetNoLimiter(default(CallerPartition)))];
        ownedLimiters.AddRange(partitions);
        var chain = PartitionedRateLimiter.CreateChained(partitions);
        ownedLimiters.Add(chain);
        options.GlobalLimiter = chain;
        options.OnRejected = async (rejection, _) =>
        {
            var retry = rejection.Lease.TryGetMetadata(MetadataName.RetryAfter, out var duration)
                ? Math.Max(1, (int)Math.Ceiling(duration.TotalSeconds)) : 1;
            rejection.HttpContext.Response.Headers.RetryAfter = retry.ToString(CultureInfo.InvariantCulture);
            await AccessProblems.Create(rejection.HttpContext, StatusCodes.Status429TooManyRequests, "request-budget-exceeded")
                .ExecuteAsync(rejection.HttpContext);
        };
    }

    public void Configure(RequestTimeoutOptions options) => options.AddPolicy(TimeoutPolicy, new RequestTimeoutPolicy
    {
        Timeout = TimeSpan.FromSeconds(configuration.Value.RequestTimeoutSeconds),
        TimeoutStatusCode = StatusCodes.Status504GatewayTimeout,
        WriteTimeoutResponse = context => AccessProblems.Create(context, StatusCodes.Status504GatewayTimeout, "request-timeout").ExecuteAsync(context)
    });

    private static TokenBucketRateLimiterOptions Bucket(int permits) => new()
    {
        TokenLimit = permits,
        TokensPerPeriod = permits,
        ReplenishmentPeriod = TimeSpan.FromMinutes(1),
        AutoReplenishment = false, // The partition helper uses its shared timer for elapsed-time refill.
        QueueLimit = 0
    };

    private TokenBucketRateLimiterOptions CallerBucket(int permits)
    {
        logger.LogDebug("Creating caller token bucket with {Permits} permits.", permits);
        return Bucket(permits);
    }

    public void Dispose()
    {
        // The middleware and chained facade do not own these inner partition timers.
        for (var index = ownedLimiters.Count - 1; index >= 0; index--) ownedLimiters[index].Dispose();
        ownedLimiters.Clear();
    }

    private static ConcurrencyLimiterOptions Concurrent(int permits) => new() { PermitLimit = permits, QueueLimit = 0 };

    private static bool IsApplication(HttpContext context) => context.Request.Path.StartsWithSegments("/api/v1") || context.Request.Path.StartsWithSegments("/maps");
    private static bool IsExpensive(HttpContext context) => context.GetEndpoint()?.Metadata.GetMetadata<LayerAccessMetadata>()?.Operation is LayerOperation.Query or LayerOperation.Render or LayerOperation.Edit;

    private static CallerPartition Caller(HttpContext context) => context.User.Identity?.IsAuthenticated == true
        ? new(context.User.FindFirst("tenant_id")?.Value ?? "", context.User.FindFirst("sub")!.Value)
        : new("anonymous", context.Connection.RemoteIpAddress?.ToString() ?? "unknown");
}
