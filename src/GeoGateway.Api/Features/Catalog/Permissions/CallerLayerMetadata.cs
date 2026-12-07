using System.Security.Claims;
using GeoGateway.Api.Features.AccessControl.Authorization;
using OpenGeoForge.Contracts.Catalog.Models;

namespace GeoGateway.Api.Features.Catalog.Permissions;

internal sealed class CallerLayerMetadata(LayerAccess access)
{
    internal async Task<LayerMetadata?> ReadAsync(LayerMetadata layer, ClaimsPrincipal principal)
    {
        if (!await access.AllowsAsync(principal, new LayerAccessRequest { Operation = LayerOperation.Discover, LayerId = layer.Id }))
        {
            return null;
        }
        return layer with
        {
            Permissions = layer.Permissions with
            {
                Query = layer.Permissions.Query && await access.AllowsAsync(principal, new LayerAccessRequest { Operation = LayerOperation.Query, LayerId = layer.Id }),
                Render = layer.Permissions.Render && await access.AllowsAsync(principal, new LayerAccessRequest { Operation = LayerOperation.Render, LayerId = layer.Id }),
                Edit = layer.Permissions.Edit && await access.AllowsAsync(principal, new LayerAccessRequest { Operation = LayerOperation.Edit, LayerId = layer.Id })
            }
        };
    }
}
