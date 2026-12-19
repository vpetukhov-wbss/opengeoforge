using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Options;

namespace GeoGateway.Api.Features.AccessControl.Configuration;

internal sealed class ConfigureAccessCors(IOptions<AccessControlOptions> configuration) : IConfigureOptions<CorsOptions>
{
    internal const string PolicyName = "ApplicationOrigins";
    public void Configure(CorsOptions options) => options.AddPolicy(PolicyName, policy => policy
        .WithOrigins(configuration.Value.AllowedOrigins).WithMethods("GET", "POST", "PUT", "DELETE").WithHeaders("Authorization", "Content-Type")
        .WithExposedHeaders("Retry-After", "WWW-Authenticate", "Location"));
}
