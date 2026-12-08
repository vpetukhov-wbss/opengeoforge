using System.Net;
using System.Text;
using System.Text.Json;

namespace GeoGateway.Api.Tests.AccessControl.Infrastructure;

internal sealed class DiscoveryHandler(string publicKeys) : HttpMessageHandler
{
    internal int Requests { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Requests++;
        var content = request.RequestUri?.AbsolutePath switch
        {
            "/.well-known/openid-configuration" => JsonSerializer.Serialize(new
            {
                issuer = TestTokenIssuer.Issuer,
                jwks_uri = TestTokenIssuer.Issuer + "/keys",
                id_token_signing_alg_values_supported = new[] { "RS256" }
            }),
            "/keys" => publicKeys,
            _ => throw new InvalidOperationException("Unexpected test identity-provider URL.")
        };
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(content, Encoding.UTF8, "application/json") });
    }
}
