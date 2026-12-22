namespace GeoGateway.Api.Features.Wms.Configuration;

internal sealed class WmsOptions
{
    internal const string SectionName = "Wms";
    public bool Enabled { get; set; }
    public bool ReadinessEnabled { get; set; }
    public string Origin { get; set; } = "";
    public bool AllowInsecureHttp { get; set; }
    public int RenderTimeoutSeconds { get; set; } = 8;
}
