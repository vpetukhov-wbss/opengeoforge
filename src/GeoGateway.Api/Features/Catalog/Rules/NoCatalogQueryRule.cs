using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Catalog.Rules;

internal sealed class NoCatalogQueryRule : IValidationRule<HttpRequest>
{
    public string ErrorMessage => "Query parameters are not supported by the layer catalogue.";

    public bool IsSatisfiedBy(HttpRequest value) => !value.QueryString.HasValue;
}
