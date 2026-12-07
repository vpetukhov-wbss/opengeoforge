using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.FeatureQueries.Configuration.Rules;

internal sealed class QueryDatabaseEndpointRule : IValidationRule<FeatureQueryOptions>
{
    public string ErrorMessage => "Enabled FeatureQueries require a single database host and a port from 1 to 65535.";

    public bool IsSatisfiedBy(FeatureQueryOptions value) => !value.Enabled ||
        (!string.IsNullOrWhiteSpace(value.Host) && value.Host.Length <= 253 &&
         !value.Host.Any(character => char.IsWhiteSpace(character) || character is ',' or ';' or '/') &&
         value.Port is >= 1 and <= 65535);
}
