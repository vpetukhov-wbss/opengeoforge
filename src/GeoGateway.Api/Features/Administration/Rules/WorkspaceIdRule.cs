using System.Text.RegularExpressions;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Administration.Rules;

internal sealed partial class WorkspaceIdRule : IValidationRule<string?>
{
    public string ErrorMessage => "A workspace ID must contain 1 to 64 lowercase ASCII letters or digits with single separating hyphens.";

    public bool IsSatisfiedBy(string? value) => value is { Length: >= 1 and <= 64 } && WorkspaceIdPattern().IsMatch(value);

    [GeneratedRegex(@"\A[a-z0-9]+(?:-[a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex WorkspaceIdPattern();
}
