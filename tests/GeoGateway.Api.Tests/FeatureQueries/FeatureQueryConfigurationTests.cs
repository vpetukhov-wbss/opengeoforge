using GeoGateway.Api.Features.FeatureQueries.Configuration;
using GeoGateway.Api.Features.FeatureQueries.Configuration.Rules;
using GeoGateway.Api.Tests.Infrastructure.Startup;
using Microsoft.Extensions.Options;
using Xunit;

namespace GeoGateway.Api.Tests.FeatureQueries;

public sealed class FeatureQueryConfigurationTests
{
    [Theory]
    [InlineData("localhost", 0)]
    [InlineData("localhost", 65536)]
    [InlineData("", 5432)]
    [InlineData("one,two", 5432)]
    [InlineData("one;Password=secret", 5432)]
    public void Enabled_database_requires_one_explicit_endpoint(string host, int port)
    {
        Assert.False(new QueryDatabaseEndpointRule().IsSatisfiedBy(new FeatureQueryOptions { Enabled = true, Host = host, Port = port }));
    }

    [Fact]
    public void Disabled_queries_need_no_database_or_secret_configuration()
    {
        Assert.True(new QueryDatabaseEndpointRule().IsSatisfiedBy(new FeatureQueryOptions()));
        Assert.True(new QueryDatabaseSecretRule().IsSatisfiedBy(new FeatureQueryOptions()));
    }

    [Fact]
    public async Task Secret_file_is_absolute_existing_and_bounded()
    {
        var path = Path.GetTempFileName();
        try
        {
            var rule = new QueryDatabaseSecretRule();
            Assert.False(rule.IsSatisfiedBy(new FeatureQueryOptions { Enabled = true, PasswordFile = "relative" }));
            Assert.False(rule.IsSatisfiedBy(new FeatureQueryOptions { Enabled = true, PasswordFile = path }));
            await File.WriteAllTextAsync(path, new string('x', 257), CancellationToken.None);
            Assert.False(rule.IsSatisfiedBy(new FeatureQueryOptions { Enabled = true, PasswordFile = path }));
            await File.WriteAllTextAsync(path, "synthetic-test-password", CancellationToken.None);
            Assert.True(rule.IsSatisfiedBy(new FeatureQueryOptions { Enabled = true, PasswordFile = path }));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Invalid_database_configuration_fails_the_real_process_on_start(bool includeHost)
    {
        var failure = await GatewayStartupProbe.RunInvalidAsync(new StartupProbeRequest
        {
            Arguments = includeHost ? ["--FeatureQueries:Enabled", "true", "--FeatureQueries:Host", "localhost"]
                : ["--FeatureQueries:Enabled", "true"]
        }, CancellationToken.None);
        Assert.NotEqual(0, failure.ExitCode);
        Assert.Contains(typeof(OptionsValidationException).FullName!, failure.Diagnostics);
        Assert.Contains(new QueryDatabaseSecretRule().ErrorMessage, failure.Diagnostics);
        if (!includeHost)
        {
            Assert.Contains(new QueryDatabaseEndpointRule().ErrorMessage, failure.Diagnostics);
        }
    }
}
