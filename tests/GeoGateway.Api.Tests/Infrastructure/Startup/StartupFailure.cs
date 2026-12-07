namespace GeoGateway.Api.Tests.Infrastructure.Startup;

internal sealed record StartupFailure(int ExitCode, string Diagnostics);
