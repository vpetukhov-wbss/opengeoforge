namespace GeoGateway.Api.Features.AccessControl.Authorization;

internal sealed record LayerAccessRequest
{
    public required LayerOperation Operation { get; init; }
    public string? LayerId { get; init; }
    public bool WorkspaceOnly { get; init; }
    public CancellationToken CancellationToken { get; init; }
}
