using Microsoft.IdentityModel.Tokens;

namespace GeoGateway.Api.Tests.AccessControl.Infrastructure;

internal sealed record TokenRequest
{
    public string? Subject { get; init; } = "test-user";
    public string? Tenant { get; init; } = "tenant-a";
    public string Scope { get; init; } = "ogf.layers.read ogf.features.read";
    public string[] Layers { get; init; } = ["reference-points"];
    public string Audience { get; init; } = TestTokenIssuer.Audience;
    public string Issuer { get; init; } = TestTokenIssuer.Issuer;
    public string? ClientId { get; init; }
    public DateTime? Expires { get; init; }
    public DateTime? NotBefore { get; init; }
    public bool OmitExpiration { get; init; }
    public SecurityKey? SigningKey { get; init; }
    public string Algorithm { get; init; } = SecurityAlgorithms.RsaSha256;
    public string TokenType { get; init; } = "at+jwt";
    public Dictionary<string, object> ExtraClaims { get; init; } = [];
}
