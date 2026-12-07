using GeoGateway.Api.Features.FeatureQueries.Pagination;
using GeoGateway.Api.Features.FeatureQueries.Requests;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.FeatureQueries.Rules;

internal sealed class FeatureCursorRule : IValidationRule<FeatureQuery>
{
    public string ErrorMessage => "cursor must be a continuation returned by this exact layer, operation, bbox, limit, filter and identify location.";

    public bool IsSatisfiedBy(FeatureQuery value) => value.Cursor is null ||
        (value.Cursor.Length == 104 && value.Cursor.StartsWith($"v1.{FeatureCursor.Fingerprint(value)}.", StringComparison.Ordinal) &&
         Guid.TryParseExact(value.Cursor[68..], "D", out _));
}
