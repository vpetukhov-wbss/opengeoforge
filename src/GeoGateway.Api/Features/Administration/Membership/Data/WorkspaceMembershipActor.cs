namespace GeoGateway.Api.Features.Administration.Membership.Data;

internal sealed record WorkspaceMembershipActor
{
    internal required string Issuer { get; init; }
    internal required string Subject { get; init; }
    internal required string CorrelationId { get; init; }
    internal required bool CanReadPlatform { get; init; }
    internal required bool CanWritePlatform { get; init; }
    internal required bool CanDelegatePlatform { get; init; }
    internal required bool CanReadWorkspace { get; init; }
    internal required bool CanWriteWorkspace { get; init; }
    internal required int OperationMask { get; init; }
}
