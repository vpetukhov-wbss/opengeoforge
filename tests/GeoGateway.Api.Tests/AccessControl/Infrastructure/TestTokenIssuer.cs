using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace GeoGateway.Api.Tests.AccessControl.Infrastructure;

public sealed class TestTokenIssuer : IDisposable
{
    internal const string Issuer = "https://identity.example.invalid";
    internal const string Audience = "opengeoforge-tests";
    private readonly RSA rsa = RSA.Create(2048);
    private readonly string directory = Path.Combine(Path.GetTempPath(), "opengeoforge-auth-" + Guid.NewGuid().ToString("N"));
    internal string PublicKeysPath { get; }
    internal string PublicKeysJson { get; }

    public TestTokenIssuer()
    {
        Directory.CreateDirectory(directory);
        var key = rsa.ExportParameters(false);
        PublicKeysJson = JsonSerializer.Serialize(new
        {
            keys = new[] { new { kty = "RSA", kid = "test-key", use = "sig", alg = "RS256", n = Base64UrlEncoder.Encode(key.Modulus!), e = Base64UrlEncoder.Encode(key.Exponent!) } }
        });
        PublicKeysPath = Path.Combine(directory, "public-keys.json");
        File.WriteAllText(PublicKeysPath, PublicKeysJson);
    }

    internal string Create(TokenRequest? request = null)
    {
        request ??= new TokenRequest();
        var claims = new Dictionary<string, object>(request.ExtraClaims, StringComparer.Ordinal)
        {
            ["scope"] = request.Scope,
            ["ogf_layer"] = request.Layers
        };
        if (request.Subject is not null) claims["sub"] = request.Subject;
        if (request.Tenant is not null) claims["tenant_id"] = request.Tenant;
        if (request.ClientId is not null) claims["client_id"] = request.ClientId;
        var handler = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false };
        return handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = request.Issuer,
            Audience = request.Audience,
            Claims = claims,
            NotBefore = request.NotBefore ?? DateTime.UtcNow.AddMinutes(-10),
            Expires = request.OmitExpiration ? null : request.Expires ?? DateTime.UtcNow.AddMinutes(10),
            TokenType = request.TokenType,
            SigningCredentials = new SigningCredentials(request.SigningKey ?? new RsaSecurityKey(rsa) { KeyId = "test-key" }, request.Algorithm)
        });
    }

    public void Dispose()
    {
        rsa.Dispose();
        Directory.Delete(directory, recursive: true);
    }
}
