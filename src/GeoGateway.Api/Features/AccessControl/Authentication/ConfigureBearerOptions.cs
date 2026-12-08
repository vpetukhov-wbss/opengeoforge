using GeoGateway.Api.Features.AccessControl.Authentication.Rules;
using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Features.AccessControl.Http;
using GeoGateway.Api.Validation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace GeoGateway.Api.Features.AccessControl.Authentication;

internal sealed class ConfigureBearerOptions(IOptions<AccessControlOptions> configuration) : IConfigureNamedOptions<JwtBearerOptions>
{
    private static readonly ValidatingRule<System.Security.Claims.ClaimsPrincipal> IdentityValidation = new(new SubjectClaimRule(), new AccessContextClaimsRule());
    private static readonly ValidatingRule<SecurityToken> TokenValidation = new(new SigningKeyStrengthRule());

    public void Configure(JwtBearerOptions options) => Configure(JwtBearerDefaults.AuthenticationScheme, options);

    public void Configure(string? name, JwtBearerOptions options)
    {
        if (name != JwtBearerDefaults.AuthenticationScheme)
        {
            return;
        }
        var settings = configuration.Value;
        options.MapInboundClaims = false;
        options.SaveToken = false;
        options.IncludeErrorDetails = false;
        options.RequireHttpsMetadata = true;
        options.BackchannelTimeout = TimeSpan.FromSeconds(5);
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ValidTypes = ["at+jwt", "JWT"],
            ClockSkew = TimeSpan.FromSeconds(30),
            ValidAudience = settings.Audience,
            ValidIssuer = string.IsNullOrEmpty(settings.Issuer) ? null : settings.Issuer,
            NameClaimType = "sub"
        };
        if (settings.Enabled)
        {
            if (!string.IsNullOrEmpty(settings.Authority))
            {
                options.Authority = settings.Authority;
            }
            else
            {
                options.TokenValidationParameters.IssuerSigningKeys = PublicSigningKeys.Read(settings.SigningKeysFile);
            }
        }
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = context =>
            {
                if (context.Principal is null || IdentityValidation.Validate(context.Principal).Count != 0 || TokenValidation.Validate(context.SecurityToken).Count != 0)
                {
                    context.Fail("The token has no usable access context.");
                }
                return Task.CompletedTask;
            },
            OnChallenge = async context =>
            {
                context.HandleResponse();
                context.Response.Headers.WWWAuthenticate = "Bearer";
                await AccessProblems.Create(context.HttpContext, StatusCodes.Status401Unauthorized, "authentication-required").ExecuteAsync(context.HttpContext);
            },
            OnForbidden = context => AccessProblems.Create(context.HttpContext, StatusCodes.Status403Forbidden, "access-denied").ExecuteAsync(context.HttpContext)
        };
    }
}
