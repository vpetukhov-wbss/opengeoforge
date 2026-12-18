using OpenGeoForge.Contracts.Administration.Layers.Responses;

namespace GeoGateway.Api.Features.Administration.Layers.Data;

internal readonly record struct WorkspaceLayerMutation(WorkspaceLayerMutationStatus Status, WorkspaceLayerResponse? Layer = null);
