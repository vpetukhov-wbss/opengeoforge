using System.Text.RegularExpressions;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Catalog.Rules;

internal sealed partial class LayerIdFormatRule : IValidationRule<string>
{
    public string ErrorMessage => "A layer ID must start with a lowercase ASCII letter and contain lowercase letters, digits or single separating hyphens.";

    public bool IsSatisfiedBy(string value) => LayerIdPattern().IsMatch(value);

    [GeneratedRegex(@"\A[a-z][a-z0-9]*(?:-[a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex LayerIdPattern();
}
