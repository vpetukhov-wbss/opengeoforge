using System.Globalization;
using GeoGateway.Api.Features.Catalog.Rules;
using GeoGateway.Api.Features.FeatureQueries.Rules;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.FeatureQueries.Requests;

internal static class FeatureQueryReader
{
    private static readonly ValidatingRule<string> LayerValidation = new(new LayerIdLengthRule(), new LayerIdFormatRule());
    private static readonly ValidatingRule<FeatureQueryInput> InputValidation = new(
        new FeatureQueryKeysRule(), new FeatureBoundsRule(), new FeaturePageSizeRule(),
        new FeatureNameFilterRule(), new FeatureIdRule(), new IdentifyLocationRule());
    private static readonly ValidatingRule<FeatureQuery> CursorValidation = new(new FeatureCursorRule());

    internal static FeatureQueryReadResult Read(FeatureQueryInput input)
    {
        var failures = LayerValidation.Validate(input.LayerId).Concat(InputValidation.Validate(input)).ToArray();
        if (failures.Length != 0)
        {
            return new(null, failures);
        }
        var parameters = input.Parameters;
        QueryBounds.TryParse(parameters["bbox"], out var bounds);
        var query = new FeatureQuery
        {
            LayerId = input.LayerId,
            Operation = input.Operation,
            FeatureId = input.Operation == FeatureOperation.Detail ? Guid.ParseExact(input.FeatureId!, "D") : null,
            Bounds = input.Operation == FeatureOperation.Detail ? null : bounds,
            Limit = input.Operation == FeatureOperation.Detail ? 1 : parameters.ContainsKey("limit")
                ? int.Parse(parameters["limit"].ToString(), CultureInfo.InvariantCulture) : 20,
            Name = parameters.ContainsKey("name") ? parameters["name"].ToString() : null,
            Cursor = parameters.ContainsKey("cursor") ? parameters["cursor"].ToString() : null,
            Location = input.Operation == FeatureOperation.Identify ? new(
                FeatureQueryValues.Double(parameters, "longitude"), FeatureQueryValues.Double(parameters, "latitude"),
                FeatureQueryValues.Double(parameters, "radiusMeters")) : null
        };
        var cursorFailures = CursorValidation.Validate(query);
        return new(cursorFailures.Count == 0 ? query : null, cursorFailures);
    }
}
