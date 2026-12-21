namespace OpenGeoForge.Contracts.Administration.Audit.Models;

public sealed record AdministrativeAuditEntry
{
    public required string EventId { get; init; }
    public required DateTimeOffset RecordedAt { get; init; }
    public required string ActorIssuer { get; init; }
    public required string ActorSubject { get; init; }
    public required string ActionCode { get; init; }
    public required string ResourceId { get; init; }
    public string? WorkspaceId { get; init; }
    public required string Outcome { get; init; }
    public required string CorrelationId { get; init; }
}
