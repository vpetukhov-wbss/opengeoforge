namespace GeoGateway.Api.Features.Administration.Audit;

internal sealed record AdminAuditPage(IReadOnlyList<AdminAuditEntry> Entries, long? NextBeforeEventId);
