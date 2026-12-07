using System.Security.Cryptography;
using System.Text.Json.Nodes;
using GeoGateway.Api.Tests.AccessControl.Infrastructure;
using GeoGateway.Api.Tests.Infrastructure.Startup;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace GeoGateway.Api.Tests.AccessControl;

public sealed class AccessConfigurationTests(TestTokenIssuer issuer) : IClassFixture<TestTokenIssuer>
{
    [Theory]
    [InlineData("AccessControl:Enabled", "true", "AccessControl requires")]
    [InlineData("AccessControl:Authority", "https://identity.example.invalid", "Disabled reference mode")]
    [InlineData("AccessControl:TenantId", "Tenant A", "AccessControl:TenantId")]
    [InlineData("AccessControl:AllowedOrigins:0", "https://*.example.invalid", "AllowedOrigins accepts")]
    [InlineData("AccessControl:AllowedOrigins:0", "https://client.example.invalid/path", "AllowedOrigins accepts")]
    [InlineData("AccessControl:AllowedOrigins:0", "http://remote.example.invalid", "AllowedOrigins accepts")]
    [InlineData("AccessLimits:RequestsPerMinute", "0", "AccessLimits requires")]
    [InlineData("AccessLimits:ConcurrentQueries", "9", "AccessLimits requires")]
    [InlineData("AccessLimits:ConcurrentQueriesPerCaller", "9", "AccessLimits requires")]
    [InlineData("AccessLimits:RequestTimeoutSeconds", "31", "AccessLimits requires")]
    public async Task Invalid_access_configuration_fails_startup_with_a_named_rule(string setting, string value, string error)
    {
        var failure = await GatewayStartupProbe.RunInvalidAsync(new() { Arguments = ["--" + setting, value] }, CancellationToken.None);
        Assert.NotEqual(0, failure.ExitCode);
        Assert.Contains("OptionsValidationException", failure.Diagnostics);
        Assert.Contains(error, failure.Diagnostics);
    }

    [Theory]
    [InlineData("private")]
    [InlineData("other-prime")]
    [InlineData("weak")]
    [InlineData("malformed")]
    public async Task Invalid_public_JWKS_fails_startup_before_serving_requests(string variant)
    {
        var document = JsonNode.Parse(issuer.PublicKeysJson)!;
        var key = document["keys"]![0]!;
        if (variant == "private") key["d"] = "private-material-must-be-rejected";
        if (variant == "other-prime") key["oth"] = new JsonArray("private-material-must-be-rejected");
        if (variant == "malformed") key["n"] = "%not-base64url";
        if (variant == "weak")
        {
            using var rsa = RSA.Create(1024);
            var parameters = rsa.ExportParameters(false);
            key["n"] = Base64UrlEncoder.Encode(parameters.Modulus!);
            key["e"] = Base64UrlEncoder.Encode(parameters.Exponent!);
        }
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, document.ToJsonString(), CancellationToken.None);
            var failure = await GatewayStartupProbe.RunInvalidAsync(new()
            {
                Arguments = ["--AccessControl:Enabled", "true", "--AccessControl:Issuer", TestTokenIssuer.Issuer,
                    "--AccessControl:Audience", TestTokenIssuer.Audience, "--AccessControl:SigningKeysFile", path]
            }, CancellationToken.None);
            Assert.NotEqual(0, failure.ExitCode);
            Assert.Contains("OptionsValidationException", failure.Diagnostics);
            Assert.Contains("SigningKeysFile must contain", failure.Diagnostics);
            Assert.DoesNotContain("private-material-must-be-rejected", failure.Diagnostics);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
