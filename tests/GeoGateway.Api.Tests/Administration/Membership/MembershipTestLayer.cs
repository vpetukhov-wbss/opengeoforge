namespace GeoGateway.Api.Tests.Administration.Membership;

internal readonly record struct MembershipTestLayer(Guid WorkspaceId, string Id)
{
    internal string Permissions => $"/api/v1/workspace-layers/{Id}/permissions";

    internal string Grants => $"{WorkspaceMembershipTestFixture.At(WorkspaceId)}/layers/{Id}/grants";

    internal string QueryProbe => $"/api/v1/membership-probe/{Id}";

    internal string RenderProbe => $"/maps/membership-probe/{Id}";

    internal string Grant(Guid memberId, string operation) => $"{Grants}/{memberId:D}/{operation}";
}
