using System.Security.Cryptography;
using System.Text.Json;
using GeoGateway.Api.Features.AccessControl.Authentication;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.AccessControl.Configuration.Rules;

internal sealed class PublicSigningKeysRule : IValidationRule<AccessControlOptions>
{
    public string ErrorMessage => "SigningKeysFile must contain 1–4 distinct public RSA keys (at least 2048 bits), with bounded IDs and no private key material; maximum file size 16 KiB.";

    public bool IsSatisfiedBy(AccessControlOptions value)
    {
        if (!value.Enabled || string.IsNullOrEmpty(value.SigningKeysFile))
        {
            return true;
        }
        try
        {
            return PublicSigningKeys.Read(value.SigningKeysFile).Count is >= 1 and <= 4;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or CryptographicException or JsonException or FormatException)
        {
            return false;
        }
    }
}
