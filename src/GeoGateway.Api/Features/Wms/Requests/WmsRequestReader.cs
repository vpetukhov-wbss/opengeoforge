using System.Globalization;
using GeoGateway.Api.Features.Wms.Publication;
using GeoGateway.Api.Features.Wms.Rules;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Wms.Requests;

internal static class WmsRequestReader
{
    private static readonly ValidatingRule<WmsValidationInput> Validation = new(new WmsParameterShapeRule(),
        new WmsProtocolRule(), new WmsLayerStyleRule(), new WmsCrsRule(), new WmsBoundsRule(), new WmsImageSizeRule());

    internal static WmsReadResult Read(WmsParameters parameters, IQueryCollection query)
    {
        var bounds = ParseBounds(parameters.Bbox);
        var failures = Validation.Validate(new() { Parameters = parameters, Query = query, Bounds = bounds });
        if (failures.Count != 0) return new(null, failures);
        return new(new WmsMapRequest
        {
            Version = parameters.Version!,
            Layer = ReferenceWmsLayers.Find(parameters.Layers)!,
            Crs = (parameters.Version == "1.1.1" ? parameters.Srs : parameters.Crs)!,
            Bounds = bounds!.Value,
            Width = parameters.Width!.Value,
            Height = parameters.Height!.Value,
            Transparent = parameters.Transparent is null || bool.Parse(parameters.Transparent)
        }, []);
    }

    private static WmsBounds? ParseBounds(string? text)
    {
        if (text is null || text.Length > 160) return null;
        var parts = text.Split(',');
        if (parts.Length != 4) return null;
        var values = new double[4];
        for (var index = 0; index < parts.Length; index++)
            if (!double.TryParse(parts[index], NumberStyles.Float, CultureInfo.InvariantCulture, out values[index])) return null;
        return new WmsBounds { FirstMinimum = values[0], SecondMinimum = values[1], FirstMaximum = values[2], SecondMaximum = values[3] };
    }
}
