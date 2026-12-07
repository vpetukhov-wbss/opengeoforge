using GeoGateway.Api.Features.FeatureQueries.Requests;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.FeatureQueries.Rules;

internal sealed class FeatureNameFilterRule : IValidationRule<FeatureQueryInput>
{
    public string ErrorMessage => "name must be an exact non-whitespace value of 1 to 200 characters without control characters.";

    public bool IsSatisfiedBy(FeatureQueryInput value) => !value.Parameters.ContainsKey("name") ||
        (value.Parameters["name"].ToString() is { Length: >= 1 and <= 200 } name &&
         !string.IsNullOrWhiteSpace(name) && !name.Any(char.IsControl));
}
