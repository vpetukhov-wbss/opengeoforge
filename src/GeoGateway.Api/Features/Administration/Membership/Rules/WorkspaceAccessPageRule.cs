using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Administration.Membership.Rules;

internal sealed class WorkspaceAccessPageRule : IValidationRule<WorkspaceAccessPageRequest>
{
    public string ErrorMessage => "The page size must be from 1 to 100.";

    public bool IsSatisfiedBy(WorkspaceAccessPageRequest value) => value.Size is >= 1 and <= WorkspaceAccessPageRequest.MaximumLimit;
}
