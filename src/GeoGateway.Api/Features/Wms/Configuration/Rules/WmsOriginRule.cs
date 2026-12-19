using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Wms.Configuration.Rules;

internal sealed class WmsOriginRule : IValidationRule<WmsOptions>
{
    public string ErrorMessage => "Enabled Wms requires a trusted exact HTTPS Origin without path, credentials, query or fragment; HTTP requires explicit AllowInsecureHttp for isolated development transport.";

    public bool IsSatisfiedBy(WmsOptions value) => !value.Enabled || value.Origin.Length <= 256 &&
        Uri.TryCreate(value.Origin, UriKind.Absolute, out var uri) && value.Origin == uri.GetLeftPart(UriPartial.Authority) &&
        string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment) && uri.AbsolutePath == "/" &&
        (uri.Scheme == Uri.UriSchemeHttps || value.AllowInsecureHttp && uri.Scheme == Uri.UriSchemeHttp);
}
