namespace GeoGateway.Api.Features.AccessControl.Configuration;

internal sealed class AccessLimitsOptions
{
    internal const string SectionName = "AccessLimits";
    public int RequestsPerMinute { get; set; } = 120;
    public int GlobalRequestsPerMinute { get; set; } = 600;
    public int ConcurrentRequests { get; set; } = 16;
    public int ConcurrentQueries { get; set; } = 8;
    public int ConcurrentQueriesPerCaller { get; set; } = 2;
    public int RequestTimeoutSeconds { get; set; } = 12;
}
