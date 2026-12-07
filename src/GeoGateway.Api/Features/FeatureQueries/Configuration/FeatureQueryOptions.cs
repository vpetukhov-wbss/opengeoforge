namespace GeoGateway.Api.Features.FeatureQueries.Configuration;

internal sealed class FeatureQueryOptions
{
    internal const string SectionName = "FeatureQueries";
    public bool Enabled { get; set; }
    public string Host { get; set; } = "";
    public int Port { get; set; } = 5432;
    public string PasswordFile { get; set; } = "";
    public bool UseTls { get; set; } = true;
}
