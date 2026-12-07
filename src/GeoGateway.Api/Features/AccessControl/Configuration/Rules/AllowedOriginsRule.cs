using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.AccessControl.Configuration.Rules;

internal sealed class AllowedOriginsRule : IValidationRule<AccessControlOptions>
{
    public string ErrorMessage => "AllowedOrigins accepts at most 16 distinct exact HTTPS origins (HTTP loopback for local clients), without paths, wildcards, credentials, query or fragment.";

    public bool IsSatisfiedBy(AccessControlOptions value) => value.AllowedOrigins.Length <= 16 &&
        value.AllowedOrigins.Distinct(StringComparer.Ordinal).Count() == value.AllowedOrigins.Length && value.AllowedOrigins.All(IsOrigin);

    private static bool IsOrigin(string origin) => origin.Length <= 256 && !origin.Contains('*') &&
        Uri.TryCreate(origin, UriKind.Absolute, out var uri) && string.IsNullOrEmpty(uri.UserInfo) &&
        string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment) && uri.AbsolutePath == "/" &&
        origin == uri.GetLeftPart(UriPartial.Authority) && (uri.Scheme == Uri.UriSchemeHttps ||
            uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback);
}
