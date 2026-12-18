using OpenGeoForge.Contracts.Administration.Membership.Models;

namespace GeoGateway.Api.Features.Administration.Membership.Data;

internal readonly record struct WorkspaceAccessMutation(WorkspaceAccessMutationStatus Status, WorkspaceMember? Member = null);
