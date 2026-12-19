namespace GeoGateway.Api.Features.Administration.Workspaces.Data;

internal enum WorkspaceMutationStatus
{
    Applied,
    NotFound,
    VersionConflict,
    StateConflict,
    SlugConflict
}
