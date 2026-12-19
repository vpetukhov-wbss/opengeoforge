namespace GeoGateway.Api.Features.Administration.Layers.Data;

internal enum WorkspaceLayerMutationStatus
{
    Applied,
    Denied,
    Missing,
    Paused,
    VersionConflict,
    StateConflict,
    Duplicate
}
