using GeoGateway.Api.Validation;
using OpenGeoForge.Contracts.Administration.Layers.Models;
using OpenGeoForge.Contracts.Catalog.Models;

namespace GeoGateway.Api.Features.Administration.Layers.Rules;

internal sealed class WorkspaceLayerBoundsRule : IValidationRule<WorkspaceLayerProfile>
{
    public string ErrorMessage => "Bounds require ordered CRS84 longitude and latitude within the world and an extent appropriate to the geometry type.";

    public bool IsSatisfiedBy(WorkspaceLayerProfile value)
    {
        var bounds = value.Bounds;
        if (!(bounds.West >= -180 && bounds.West <= bounds.East && bounds.East <= 180 &&
              bounds.South >= -90 && bounds.South <= bounds.North && bounds.North <= 90))
        {
            return false;
        }
        var width = bounds.West < bounds.East;
        var height = bounds.South < bounds.North;
        return value.GeometryType switch
        {
            LayerGeometryType.Point => true,
            LayerGeometryType.LineString => width || height,
            LayerGeometryType.Polygon => width && height,
            _ => false
        };
    }
}
