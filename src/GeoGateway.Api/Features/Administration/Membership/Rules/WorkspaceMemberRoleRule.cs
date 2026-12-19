using GeoGateway.Api.Validation;
using OpenGeoForge.Contracts.Administration.Membership.Models;
using OpenGeoForge.Contracts.Administration.Membership.Requests;

namespace GeoGateway.Api.Features.Administration.Membership.Rules;

internal sealed class WorkspaceMemberRoleRule : IValidationRule<CreateWorkspaceMemberRequest>
{
    public string ErrorMessage => "The member role must be member or administrator.";

    public bool IsSatisfiedBy(CreateWorkspaceMemberRequest value) => value.Role is WorkspaceMemberRole.Member or WorkspaceMemberRole.Administrator;
}
