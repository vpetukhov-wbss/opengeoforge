using GeoGateway.Api.Features.AccessControl.Configuration;
using Microsoft.AspNetCore.Http;

namespace GeoGateway.Api.Tests.AccessControl.Infrastructure;

internal sealed record AccessProbeRequest
{
    public required TestTokenIssuer Issuer { get; init; }
    public Action<AccessLimitsOptions> ConfigureLimits { get; init; } = _ => { };
    public RequestDelegate Handler { get; init; } = context => context.Response.WriteAsync("ok", context.RequestAborted);
}
