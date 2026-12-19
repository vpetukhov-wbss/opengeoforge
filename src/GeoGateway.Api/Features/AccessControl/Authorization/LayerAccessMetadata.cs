namespace GeoGateway.Api.Features.AccessControl.Authorization;

internal sealed record LayerAccessMetadata(LayerOperation Operation, bool WorkspaceOnly = false)
{
    public string? LayerQueryParameter { get; init; }
}
