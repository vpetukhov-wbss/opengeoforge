namespace GeoGateway.Api.Features.AccessControl.Configuration;

internal sealed class AccessControlOptions
{
    internal const string SectionName = "AccessControl";
    public bool Enabled { get; set; }
    public string Authority { get; set; } = "";
    public string Issuer { get; set; } = "";
    public string Audience { get; set; } = "";
    public string SigningKeysFile { get; set; } = "";
    public string TenantId { get; set; } = "";
    public string[] AllowedOrigins { get; set; } = [];
}
