namespace GeoGateway.Api.Tests.Health.Infrastructure;

internal sealed record StartupFailure(int ExitCode, string Diagnostics);
