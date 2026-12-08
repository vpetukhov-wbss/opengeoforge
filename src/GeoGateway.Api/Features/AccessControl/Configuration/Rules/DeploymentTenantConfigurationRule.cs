using System.Text.RegularExpressions;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.AccessControl.Configuration.Rules;

internal sealed partial class DeploymentTenantConfigurationRule : IValidationRule<AccessControlOptions>
{
    public string ErrorMessage => "AccessControl:TenantId must be empty or a lowercase ASCII tenant ID of 1 to 64 letters, digits or hyphens.";

    public bool IsSatisfiedBy(AccessControlOptions value) => string.IsNullOrEmpty(value.TenantId) || TenantPattern().IsMatch(value.TenantId);

    [GeneratedRegex("\\A[a-z0-9][a-z0-9-]{0,63}\\z", RegexOptions.CultureInvariant)]
    private static partial Regex TenantPattern();
}
