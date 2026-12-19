namespace GeoGateway.Api.Features.Administration.Membership.Data;

internal readonly record struct WorkspaceLayerAccess(Guid WorkspaceId, int OperationMask);
