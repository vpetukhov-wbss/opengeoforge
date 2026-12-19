using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Administration.Workspaces.Rules;

internal sealed class WorkspacePageRule : IValidationRule<WorkspacePageRequest>
{
    public string ErrorMessage => "The page size must be from 1 to 100.";

    public bool IsSatisfiedBy(WorkspacePageRequest value) => value.Size is >= 1 and <= WorkspacePageRequest.MaximumLimit;
}
