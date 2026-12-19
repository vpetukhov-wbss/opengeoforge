namespace GeoGateway.Api.Features.Administration.Audit;

internal sealed record AdminAuditEvent
{
    public required string ActorIssuer { get; init; }
    public required string ActorSubject { get; init; }
    public required string ActionCode { get; init; }
    public required string ResourceId { get; init; }
    public string? WorkspaceId { get; init; }
    public required AdminAuditOutcome Outcome { get; init; }
    public required string CorrelationId { get; init; }
}
