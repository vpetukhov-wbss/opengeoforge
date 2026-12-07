using System.Net;

namespace GeoGateway.Api.Tests.AccessControl;

public sealed record OperationCase
{
    public required string Scope { get; init; }
    public required string Layer { get; init; }
    public required string Tenant { get; init; }
    public required HttpStatusCode Status { get; init; }
}
