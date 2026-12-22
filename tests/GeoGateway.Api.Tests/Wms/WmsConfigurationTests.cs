using GeoGateway.Api.Tests.Infrastructure.Startup;
using Xunit;

namespace GeoGateway.Api.Tests.Wms;

public sealed class WmsConfigurationTests
{
    [Theory]
    [InlineData("Wms:Enabled", "true", "Enabled Wms requires")]
    [InlineData("Wms:ReadinessEnabled", "true", "Wms:ReadinessEnabled")]
    [InlineData("Wms:RenderTimeoutSeconds", "0", "Wms:RenderTimeoutSeconds")]
    [InlineData("Wms:RenderTimeoutSeconds", "11", "Wms:RenderTimeoutSeconds")]
    public async Task Invalid_settings_fail_startup_with_named_rules(string setting, string value, string error)
    {
        var failure = await GatewayStartupProbe.RunInvalidAsync(new() { Arguments = ["--" + setting, value] }, CancellationToken.None);
        Assert.NotEqual(0, failure.ExitCode);
        Assert.Contains("OptionsValidationException", failure.Diagnostics);
        Assert.Contains(error, failure.Diagnostics);
    }

    [Theory]
    [InlineData("http://renderer.invalid")]
    [InlineData("https://user:secret@renderer.invalid")]
    [InlineData("https://renderer.invalid/path")]
    [InlineData("https://renderer.invalid?url=unsafe")]
    public async Task Unsafe_origin_shapes_fail_startup(string origin)
    {
        var failure = await GatewayStartupProbe.RunInvalidAsync(new() { Arguments = ["--Wms:Enabled", "true", "--Wms:Origin", origin] }, CancellationToken.None);
        Assert.NotEqual(0, failure.ExitCode);
        Assert.Contains("OptionsValidationException", failure.Diagnostics);
        Assert.Contains("Enabled Wms requires", failure.Diagnostics);
    }
}
