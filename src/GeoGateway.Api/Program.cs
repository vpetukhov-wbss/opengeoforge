using GeoGateway.Api.Configuration;
using GeoGateway.Api.Features.Health;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOptions<GatewayOptions>()
    .BindConfiguration(GatewayOptions.SectionName)
    .Validate(
        static options => !string.IsNullOrWhiteSpace(options.ServiceName) && options.ServiceName.Length <= 64,
        "Gateway:ServiceName must contain 1 to 64 characters and cannot be whitespace.")
    .ValidateOnStart();

builder.Services.AddHealthChecks()
    .AddCheck<StartupReadinessCheck>("startup", tags: ["ready"]);

var app = builder.Build();

app.MapHealthEndpoints();

app.Run();

public partial class Program;
