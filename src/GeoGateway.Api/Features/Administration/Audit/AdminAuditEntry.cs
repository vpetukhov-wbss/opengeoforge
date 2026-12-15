namespace GeoGateway.Api.Features.Administration.Audit;

internal sealed record AdminAuditEntry
{
    public required long EventId { get; init; }
    public required DateTimeOffset RecordedAt { get; init; }
    public required short SchemaVersion { get; init; }
    public required AdminAuditEvent Event { get; init; }
}
