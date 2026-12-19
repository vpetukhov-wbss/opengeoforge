using System.Security.Claims;
using GeoGateway.Api.Features.AccessControl.Authorization.Rules;
using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Features.Administration.Audit.Rules;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace GeoGateway.Api.Features.Administration;

internal static class PlatformAdminAccess
{
    internal const string ReadScope = "ogf.admin.platform.read";
    internal const string WriteScope = "ogf.admin.platform.write";
    internal const string DelegateScope = "ogf.admin.platform.delegate";

    internal static void Require(AuthorizationPolicyBuilder policy, string scope) => policy
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .RequireAssertion(context => context.Resource is HttpContext http &&
            BelongsToDeployment(context.User, http.RequestServices.GetRequiredService<IOptions<AccessControlOptions>>().Value) &&
            HasScope(context.User, scope));

    internal static bool BelongsToDeployment(ClaimsPrincipal caller, AccessControlOptions settings) =>
        settings.Enabled && DeploymentTenantRule.Matches(caller, settings.TenantId);

    internal static bool HasScope(ClaimsPrincipal caller, string scope) =>
        RequiredScopeRule.HasScope(caller, scope) &&
        (scope is not (WriteScope or DelegateScope) || AdminAuditActorRule.IsValid(caller.FindFirstValue("iss"), caller.FindFirstValue("sub")));
}
