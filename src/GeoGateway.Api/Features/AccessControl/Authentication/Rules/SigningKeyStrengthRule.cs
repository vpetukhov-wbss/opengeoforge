using GeoGateway.Api.Validation;
using Microsoft.IdentityModel.Tokens;

namespace GeoGateway.Api.Features.AccessControl.Authentication.Rules;

internal sealed class SigningKeyStrengthRule : IValidationRule<SecurityToken>
{
    public string ErrorMessage => "Access tokens require an RSA signing key of at least 2048 bits.";

    public bool IsSatisfiedBy(SecurityToken value) => value.SigningKey is { KeySize: >= 2048 } key &&
        (key is RsaSecurityKey || key is JsonWebKey { Kty: "RSA" });
}
