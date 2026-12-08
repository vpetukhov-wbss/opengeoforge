using System.Security.Claims;
using GeoGateway.Api.Features.AccessControl.Configuration;

namespace GeoGateway.Api.Features.AccessControl.Authorization;

internal sealed record LayerAuthorizationInput
{
    public required ClaimsPrincipal Principal { get; init; }
    public required LayerAccessRequest Resource { get; init; }
    public required AccessControlOptions Configuration { get; init; }
}
