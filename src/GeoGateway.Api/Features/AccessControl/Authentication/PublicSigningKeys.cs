using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace GeoGateway.Api.Features.AccessControl.Authentication;

internal static class PublicSigningKeys
{
    internal static IReadOnlyList<SecurityKey> Read(string path)
    {
        var info = new FileInfo(path);
        if (!Path.IsPathFullyQualified(path) || !info.Exists || info.Length is < 1 or > 16384)
        {
            throw new InvalidDataException("Invalid public signing-key file.");
        }
        var document = new JsonWebKeySet(File.ReadAllText(path)); // Trusted startup configuration, never request I/O.
        if (document.Keys.Count is < 1 or > 4 || document.Keys.Select(key => key.Kid).Distinct(StringComparer.Ordinal).Count() != document.Keys.Count)
        {
            throw new InvalidDataException("Invalid public signing-key count or IDs.");
        }
        foreach (var key in document.Keys)
        {
            if (key.Kty != "RSA" || string.IsNullOrWhiteSpace(key.Kid) || key.Kid.Length > 64 ||
                !string.IsNullOrEmpty(key.D) || !string.IsNullOrEmpty(key.P) || !string.IsNullOrEmpty(key.Q) ||
                !string.IsNullOrEmpty(key.DP) || !string.IsNullOrEmpty(key.DQ) || !string.IsNullOrEmpty(key.QI) ||
                key.Oth?.Any() == true ||
                !string.IsNullOrEmpty(key.K) || (key.Use is not null && key.Use != "sig") || (key.Alg is not null && key.Alg != "RS256"))
            {
                throw new InvalidDataException("Only public RSA signing keys are supported.");
            }
            using var rsa = RSA.Create();
            rsa.ImportParameters(new RSAParameters { Modulus = Base64UrlEncoder.DecodeBytes(key.N), Exponent = Base64UrlEncoder.DecodeBytes(key.E) });
            if (rsa.KeySize < 2048)
            {
                throw new InvalidDataException("RSA signing keys require at least 2048 bits.");
            }
        }
        return document.GetSigningKeys().ToArray();
    }
}
