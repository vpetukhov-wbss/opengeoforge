using GeoGateway.Api.Configuration;
using GeoGateway.Api.Configuration.Rules;
using GeoGateway.Api.Features.Health;
using GeoGateway.Api.Features.Layers;
using GeoGateway.Api.Infrastructure.Http;
using GeoGateway.Api.Validation;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<IValidationRule<GatewayOptions>, RequiredServiceNameRule>();
builder.Services.AddSingleton<IValidationRule<GatewayOptions>, ServiceNameLengthRule>();
builder.Services.AddSingleton<IValidateOptions<GatewayOptions>, RuleOptionsValidator<GatewayOptions>>();

builder.Services.AddOptions<GatewayOptions>()
    .BindConfiguration(GatewayOptions.SectionName)
    .ValidateOnStart();

builder.Services.AddHealthChecks()
    .AddCheck<StartupReadinessCheck>("startup", tags: ["ready"]);

builder.Services.AddSingleton<PublishedLayerCatalogue>();
builder.Services.AddPublicApi();

var app = builder.Build();

app.UsePublicApiErrors();
app.MapHealthEndpoints();
app.MapLayerEndpoints();
app.MapPublicOpenApi();

app.Run();

public partial class Program;
