using System.Text.Json.Serialization;

namespace OpenGeoForge.Contracts.FeatureQueries.Models;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(PointGeometry), "Point")]
[JsonDerivedType(typeof(LineStringGeometry), "LineString")]
[JsonDerivedType(typeof(PolygonGeometry), "Polygon")]
public abstract record GeoJsonGeometry;
