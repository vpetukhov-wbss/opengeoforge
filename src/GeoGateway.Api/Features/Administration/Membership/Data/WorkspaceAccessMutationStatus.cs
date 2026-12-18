namespace GeoGateway.Api.Features.Administration.Membership.Data;

internal enum WorkspaceAccessMutationStatus
{
    Applied,
    Unchanged,
    Conflict,
    Denied,
    Paused,
    Missing
}
