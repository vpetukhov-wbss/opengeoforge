using System.ComponentModel;

namespace OpenGeoForge.Contracts.Catalog.Models;

[Description("Delivery operations implemented at the public Gateway. Private infrastructure support does not enable a public capability.")]
public sealed record LayerDeliveryCapabilities
{
    public required bool GeoJson { get; init; }

    public required bool Wms { get; init; }

    public required bool Wmts { get; init; }

    public required bool Mvt { get; init; }
}
