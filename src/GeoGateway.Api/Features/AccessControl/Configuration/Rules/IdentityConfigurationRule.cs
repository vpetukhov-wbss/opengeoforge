using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.AccessControl.Configuration.Rules;

internal sealed class IdentityConfigurationRule : IValidationRule<AccessControlOptions>
{
    public string ErrorMessage => "AccessControl requires either an HTTPS Authority or a local public JWKS file with HTTPS Issuer, plus a bounded Audience. Disabled reference mode accepts no identity or tenant configuration.";

    public bool IsSatisfiedBy(AccessControlOptions value)
    {
        if (!value.Enabled)
        {
            return string.IsNullOrEmpty(value.Authority) && string.IsNullOrEmpty(value.Issuer) &&
                string.IsNullOrEmpty(value.Audience) && string.IsNullOrEmpty(value.SigningKeysFile) && string.IsNullOrEmpty(value.TenantId);
        }
        return !string.IsNullOrWhiteSpace(value.Audience) && value.Audience.Length <= 256 && !value.Audience.Any(char.IsControl) &&
            (string.IsNullOrEmpty(value.SigningKeysFile)
                ? IsHttpsEndpoint(value.Authority) && (string.IsNullOrEmpty(value.Issuer) || IsHttpsEndpoint(value.Issuer))
                : string.IsNullOrEmpty(value.Authority) && IsHttpsEndpoint(value.Issuer));
    }

    private static bool IsHttpsEndpoint(string text) => text.Length <= 2048 && Uri.TryCreate(text, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment);
}
