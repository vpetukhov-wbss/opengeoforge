namespace GeoGateway.Api.Features.AccessControl.Authorization;

internal sealed record LayerAccessMetadata(LayerOperation Operation, bool WorkspaceOnly = false);
