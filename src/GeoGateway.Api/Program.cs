using GeoGateway.Api.Configuration;
using GeoGateway.Api.Configuration.Rules;
using GeoGateway.Api.Features.AccessControl;
using GeoGateway.Api.Features.Administration;
using GeoGateway.Api.Features.Catalog;
using GeoGateway.Api.Features.Catalog.Permissions;
using GeoGateway.Api.Features.FeatureQueries;
using GeoGateway.Api.Features.Health;
using GeoGateway.Api.Features.Wms;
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

builder.Services.AddSingleton<PostgresReadinessCheck>();
builder.Services.AddHostedService<PostgresReadinessMonitor>();
builder.Services.AddHealthChecks()
    .AddCheck<StartupReadinessCheck>("startup", tags: ["ready"])
    .AddCheck<PostgresReadinessCheck>("postgres", tags: ["ready"]);

builder.Services.AddSingleton<PublishedLayerCatalog>();
builder.Services.AddScoped<CallerLayerMetadata>();
builder.Services.AddPublicApi();
builder.Services.AddFeatureQueries();
builder.Services.AddAccessControl();
builder.Services.AddAdministration();
builder.Services.AddWms();

var app = builder.Build();

app.UsePublicApiErrors();
app.UseAccessControl();
app.MapHealthEndpoints();
app.MapAdministrationEndpoints();
app.MapCatalogEndpoints();
app.MapFeatureQueries();
app.MapWms();
app.MapPublicOpenApi();

app.Run();

public partial class Program;
