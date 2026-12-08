using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace GeoGateway.Api.Features.AccessControl.Authorization;

internal sealed class LayerAccess(IAuthorizationService authorization)
{
    internal const string PolicyName = "LayerAccess";
    internal async Task<bool> AllowsAsync(ClaimsPrincipal principal, LayerAccessRequest resource) =>
        (await authorization.AuthorizeAsync(principal, resource, PolicyName)).Succeeded;
}
