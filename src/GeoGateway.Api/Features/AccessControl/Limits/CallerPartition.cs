namespace GeoGateway.Api.Features.AccessControl.Limits;

internal readonly record struct CallerPartition(string Tenant, string Subject);
