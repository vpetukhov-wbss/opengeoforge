using GeoGateway.Api.Features.FeatureQueries.Pagination;
using GeoGateway.Api.Features.FeatureQueries.Requests;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.FeatureQueries.Rules;

internal sealed class FeatureCursorRule : IValidationRule<FeatureQuery>
{
    public string ErrorMessage => "cursor must be a continuation returned by this exact layer, operation, bbox, limit, filter and identify location.";

    public bool IsSatisfiedBy(FeatureQuery value) => FeatureCursor.Matches(value);
}
