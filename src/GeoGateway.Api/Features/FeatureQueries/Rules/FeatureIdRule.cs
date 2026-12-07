using GeoGateway.Api.Features.FeatureQueries.Requests;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.FeatureQueries.Rules;

internal sealed class FeatureIdRule : IValidationRule<FeatureQueryInput>
{
    public string ErrorMessage => "featureId must be a UUID in canonical hyphenated form.";

    public bool IsSatisfiedBy(FeatureQueryInput value) => value.Operation != FeatureOperation.Detail ||
        Guid.TryParseExact(value.FeatureId, "D", out _);
}
