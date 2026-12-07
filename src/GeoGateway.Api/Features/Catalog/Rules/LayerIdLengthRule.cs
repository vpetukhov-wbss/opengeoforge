using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Catalog.Rules;

internal sealed class LayerIdLengthRule : IValidationRule<string>
{
    public string ErrorMessage => "A layer ID must contain 1 to 64 characters.";

    public bool IsSatisfiedBy(string value) => value.Length is >= 1 and <= 64;
}
