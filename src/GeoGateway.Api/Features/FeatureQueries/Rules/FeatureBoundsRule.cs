using GeoGateway.Api.Features.FeatureQueries.Requests;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.FeatureQueries.Rules;

internal sealed class FeatureBoundsRule : IValidationRule<FeatureQueryInput>
{
    public string ErrorMessage => "bbox must contain four finite west,south,east,north coordinates within [-180,180]/[-90,90], west < east, south < north, and each span <= 1 degree; split antimeridian queries.";

    public bool IsSatisfiedBy(FeatureQueryInput value) => value.Operation == FeatureOperation.Detail ||
        (QueryBounds.TryParse(value.Parameters["bbox"], out var bounds) &&
         bounds.West >= -180 && bounds.East <= 180 && bounds.South >= -90 && bounds.North <= 90 &&
         bounds.West < bounds.East && bounds.South < bounds.North &&
         bounds.East - bounds.West <= 1 && bounds.North - bounds.South <= 1);
}
