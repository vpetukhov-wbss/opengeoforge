using System.Security.Claims;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Administration.Rules;

internal sealed class WorkspaceAdminGrantRule : IValidationRule<Claim[]>
{
    internal const int MaximumGrants = 64;
    private static readonly WorkspaceIdRule WorkspaceIds = new();
    public string ErrorMessage => "Workspace administration requires at most 64 exact workspace IDs.";

    public bool IsSatisfiedBy(Claim[] value) => value.Length <= MaximumGrants && value.All(static claim =>
        claim.ValueType == ClaimValueTypes.String && WorkspaceIds.IsSatisfiedBy(claim.Value));
}
