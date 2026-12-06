using System.ComponentModel;

namespace OpenGeoForge.Contracts.Layers;

[Description("Delivery operations implemented at the public Gateway. Private infrastructure support does not enable a public capability.")]
public sealed record LayerDeliveryCapabilities(bool GeoJson, bool Wms, bool Wmts, bool Mvt);
