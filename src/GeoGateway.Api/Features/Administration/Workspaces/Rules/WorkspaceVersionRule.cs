using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Administration.Workspaces.Rules;

internal sealed class WorkspaceVersionRule : IValidationRule<Guid>
{
    public string ErrorMessage => "The current workspace version is required.";

    public bool IsSatisfiedBy(Guid value) => value != Guid.Empty;
}
