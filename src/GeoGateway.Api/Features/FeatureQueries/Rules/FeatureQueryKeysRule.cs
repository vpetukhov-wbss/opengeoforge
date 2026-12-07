using GeoGateway.Api.Features.FeatureQueries.Requests;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.FeatureQueries.Rules;

internal sealed class FeatureQueryKeysRule : IValidationRule<FeatureQueryInput>
{
    private static readonly string[] ListKeys = ["bbox", "limit", "name", "cursor"];
    private static readonly string[] IdentifyKeys = ["bbox", "limit", "name", "cursor", "longitude", "latitude", "radiusMeters"];
    public string ErrorMessage => "Use only documented, case-sensitive query parameters, once each, with values no longer than 512 characters. Detail accepts none.";

    public bool IsSatisfiedBy(FeatureQueryInput value)
    {
        var allowed = value.Operation switch
        {
            FeatureOperation.List => ListKeys,
            FeatureOperation.Identify => IdentifyKeys,
            _ => []
        };
        return value.Parameters.Count <= allowed.Length && value.Parameters.All(parameter =>
            allowed.Contains(parameter.Key, StringComparer.Ordinal) && parameter.Value.Count == 1 && parameter.Value[0]?.Length <= 512);
    }
}
