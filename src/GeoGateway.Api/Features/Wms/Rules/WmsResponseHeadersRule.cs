using System.Net;
using GeoGateway.Api.Features.Wms.Rendering;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Wms.Rules;

internal sealed class WmsResponseHeadersRule : IValidationRule<HttpResponseMessage>
{
    public string ErrorMessage => "The renderer must return HTTP 200, image/png and a bounded response length.";
    public bool IsSatisfiedBy(HttpResponseMessage value) => value.StatusCode == HttpStatusCode.OK &&
        string.Equals(value.Content.Headers.ContentType?.MediaType, "image/png", StringComparison.OrdinalIgnoreCase) &&
        (value.Content.Headers.ContentLength is null or <= WmsRenderer.MaximumResponseBytes);
}
