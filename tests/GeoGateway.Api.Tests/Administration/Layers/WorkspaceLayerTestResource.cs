using static GeoGateway.Api.Tests.Administration.Membership.WorkspaceMembershipTestFixture;

namespace GeoGateway.Api.Tests.Administration.Layers;

internal readonly record struct WorkspaceLayerTestResource(Guid WorkspaceId, string Id)
{
    internal static string AdministrativeList(Guid workspaceId) => At(workspaceId) + "/layers";

    internal static string PublishedList(Guid workspaceId) => $"/api/v1/workspaces/{workspaceId:D}/layers";

    internal string Administrative => $"{AdministrativeList(WorkspaceId)}/{Id}";

    internal string PublicMetadata => $"/api/v1/layers/{Id}";

    internal string Grant(Guid memberId, string operation) => $"{Administrative}/grants/{memberId:D}/{operation}";
}
