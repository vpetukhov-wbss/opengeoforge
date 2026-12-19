using System.Security.Claims;
using System.Text.RegularExpressions;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Administration.Rules;

internal sealed partial class WorkspaceAdminGrantRule : IValidationRule<Claim[]>
{
    internal const int MaximumGrants = 64;
    public string ErrorMessage => "Workspace administration requires at most 64 exact workspace IDs.";

    public bool IsSatisfiedBy(Claim[] value) => value.Length <= MaximumGrants && value.All(static claim =>
        claim.ValueType == ClaimValueTypes.String && claim.Value.Length is >= 1 and <= 64 && WorkspaceIdPattern().IsMatch(claim.Value));

    [GeneratedRegex(@"\A[a-z0-9]+(?:-[a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex WorkspaceIdPattern();
}
