using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Layers.Rules;

internal sealed class NoCatalogueQueryRule : IValidationRule<HttpRequest>
{
    public string ErrorMessage => "Query parameters are not supported by the layer catalogue.";

    public bool IsSatisfiedBy(HttpRequest value) => !value.QueryString.HasValue;
}
