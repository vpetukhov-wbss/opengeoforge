using System.Globalization;
using GeoGateway.Api.Features.FeatureQueries.Requests;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.FeatureQueries.Rules;

internal sealed class FeaturePageSizeRule : IValidationRule<FeatureQueryInput>
{
    public string ErrorMessage => "limit must be an integer from 1 to 100; the default is 20.";

    public bool IsSatisfiedBy(FeatureQueryInput value) => !value.Parameters.ContainsKey("limit") ||
        (int.TryParse(value.Parameters["limit"], NumberStyles.None, CultureInfo.InvariantCulture, out var limit) && limit is >= 1 and <= 100);
}
