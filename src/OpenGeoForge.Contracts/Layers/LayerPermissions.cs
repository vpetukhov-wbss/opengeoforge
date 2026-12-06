using System.ComponentModel;

namespace OpenGeoForge.Contracts.Layers;

[Description("Effective permissions for this response. Only anonymous reference-metadata discovery is currently available.")]
public sealed record LayerPermissions(bool Discover, bool Query, bool Render, bool Edit);
