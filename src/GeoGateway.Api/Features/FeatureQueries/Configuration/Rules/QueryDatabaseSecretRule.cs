using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.FeatureQueries.Configuration.Rules;

internal sealed class QueryDatabaseSecretRule : IValidationRule<FeatureQueryOptions>
{
    public string ErrorMessage => "Enabled FeatureQueries require an absolute, existing password file of 1 to 256 bytes.";

    public bool IsSatisfiedBy(FeatureQueryOptions value) => !value.Enabled ||
        (Path.IsPathFullyQualified(value.PasswordFile) && File.Exists(value.PasswordFile) &&
         new FileInfo(value.PasswordFile).Length is >= 1 and <= 256);
}
