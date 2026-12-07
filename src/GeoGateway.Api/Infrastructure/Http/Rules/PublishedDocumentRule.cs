using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Infrastructure.Http.Rules;

internal sealed class PublishedDocumentRule : IValidationRule<HttpContext>
{
    public string ErrorMessage => "The requested API document is not available.";

    public bool IsSatisfiedBy(HttpContext value) => value.Request.RouteValues["documentName"] is "v1";
}
