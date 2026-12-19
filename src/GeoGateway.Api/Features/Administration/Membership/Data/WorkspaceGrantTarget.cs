namespace GeoGateway.Api.Features.Administration.Membership.Data;

internal readonly record struct WorkspaceGrantTarget(Guid WorkspaceId, string LayerId, Guid MemberId);
