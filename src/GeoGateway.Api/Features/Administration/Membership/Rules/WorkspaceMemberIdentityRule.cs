using GeoGateway.Api.Features.Administration.Audit.Rules;
using GeoGateway.Api.Validation;
using OpenGeoForge.Contracts.Administration.Membership.Requests;

namespace GeoGateway.Api.Features.Administration.Membership.Rules;

internal sealed class WorkspaceMemberIdentityRule : IValidationRule<CreateWorkspaceMemberRequest>
{
    public string ErrorMessage => "A member requires a bounded HTTPS issuer and a non-blank subject.";

    public bool IsSatisfiedBy(CreateWorkspaceMemberRequest value) => AdminAuditActorRule.IsValid(value.Issuer, value.Subject);
}
