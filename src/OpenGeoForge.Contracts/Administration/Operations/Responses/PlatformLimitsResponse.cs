namespace OpenGeoForge.Contracts.Administration.Operations.Responses;

public sealed record PlatformLimitsResponse
{
    public required int RequestsPerMinute { get; init; }
    public required int GlobalRequestsPerMinute { get; init; }
    public required int ConcurrentRequests { get; init; }
    public required int ConcurrentQueries { get; init; }
    public required int ConcurrentQueriesPerCaller { get; init; }
    public required int RequestTimeoutSeconds { get; init; }
    public int? WmsRenderTimeoutSeconds { get; init; }
}
