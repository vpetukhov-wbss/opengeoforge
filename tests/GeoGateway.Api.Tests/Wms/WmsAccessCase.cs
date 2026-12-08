using System.Net;

namespace GeoGateway.Api.Tests.Wms;

public sealed record WmsAccessCase
{
    public required string Scope { get; init; }
    public required string Layer { get; init; }
    public required string Tenant { get; init; }
    public required HttpStatusCode Expected { get; init; }
}
