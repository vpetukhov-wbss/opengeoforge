using OpenGeoForge.Contracts.Administration.Workspaces.Responses;

namespace GeoGateway.Api.Features.Administration.Workspaces.Data;

internal readonly record struct WorkspaceMutationResult(WorkspaceMutationStatus Status, WorkspaceResponse? Workspace = null);
