using GeoGateway.Api.Validation;
using OpenGeoForge.Contracts.Administration.Layers.Models;

namespace GeoGateway.Api.Features.Administration.Layers.Rules;

internal sealed class WorkspaceLayerGeometryRule : IValidationRule<WorkspaceLayerProfile>
{
    public string ErrorMessage => "The profile requires Point, LineString or Polygon and source CRS EPSG:4326 or EPSG:3857.";

    public bool IsSatisfiedBy(WorkspaceLayerProfile value) =>
        Enum.IsDefined(value.GeometryType) && value.SourceCrs is "EPSG:4326" or "EPSG:3857";
}
