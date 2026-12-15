namespace GeoGateway.Api.Features.Administration.Audit;

internal readonly record struct AdminAuditPageRequest(int Limit, long? BeforeEventId = null);
