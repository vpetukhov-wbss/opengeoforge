using GeoGateway.Api.Features.FeatureQueries.Requests;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.FeatureQueries.Rules;

internal sealed class IdentifyLocationRule : IValidationRule<FeatureQueryInput>
{
    public string ErrorMessage => "Identify requires finite longitude/latitude inside bbox and radiusMeters from 1 to 500; distances use geodesic metres.";

    public bool IsSatisfiedBy(FeatureQueryInput value) => value.Operation != FeatureOperation.Identify ||
        (QueryBounds.TryParse(value.Parameters["bbox"], out var bounds) &&
         FeatureQueryValues.TryDouble(value.Parameters["longitude"], out var longitude) && longitude is >= -180 and <= 180 &&
         FeatureQueryValues.TryDouble(value.Parameters["latitude"], out var latitude) && latitude is >= -90 and <= 90 &&
         FeatureQueryValues.TryDouble(value.Parameters["radiusMeters"], out var radius) && radius is >= 1 and <= 500 &&
         longitude >= bounds.West && longitude <= bounds.East && latitude >= bounds.South && latitude <= bounds.North);
}
