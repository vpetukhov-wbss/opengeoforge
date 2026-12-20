using OpenGeoForge.Contracts.Administration.Audit.Models;

namespace OpenGeoForge.Contracts.Administration.Audit.Responses;

public sealed record AdministrativeAuditResponse
{
    public required IReadOnlyList<AdministrativeAuditEntry> Entries { get; init; }
    public string? NextBefore { get; init; }
}
