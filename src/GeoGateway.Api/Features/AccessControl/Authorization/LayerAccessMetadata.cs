namespace GeoGateway.Api.Features.AccessControl.Authorization;

internal sealed record LayerAccessMetadata(LayerOperation Operation)
{
    public string? LayerQueryParameter { get; init; }
}
