using GeoGateway.Api.Features.Catalog;
using GeoGateway.Api.Features.Catalog.Errors;
using GeoGateway.Api.Features.FeatureQueries.Data;
using GeoGateway.Api.Features.FeatureQueries.Errors;
using GeoGateway.Api.Features.FeatureQueries.Requests;
using Npgsql;
using OpenGeoForge.Contracts.FeatureQueries.Responses;

namespace GeoGateway.Api.Features.FeatureQueries.Endpoints;

internal static class FeatureQueryHandler
{
    internal static async Task<IResult> HandleAsync(FeatureQueryInput input, HttpContext context,
        PublishedLayerCatalog catalog, FeatureQueryStore store, CancellationToken cancellationToken)
    {
        var read = FeatureQueryReader.Read(input);
        if (read.Query is not { } query)
        {
            return FeatureQueryProblems.Invalid(context, read.Failures);
        }
        if (catalog.Find(query.LayerId) is null)
        {
            return CatalogProblems.LayerNotFound(context);
        }
        if (!store.Enabled)
        {
            return FeatureQueryProblems.Unavailable(context);
        }
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            var page = await store.ReadAsync(query, deadline.Token);
            if (page.Failures.Count != 0)
            {
                return FeatureQueryProblems.VertexLimit(context, page.Failures);
            }
            if (query.Operation == FeatureOperation.Detail)
            {
                return page.Features.Count == 0 ? FeatureQueryProblems.NotFound(context) :
                    TypedResults.Json(page.Features[0], contentType: "application/geo+json");
            }
            return TypedResults.Json(new GeoJsonFeatureCollection
            {
                Features = page.Features,
                NextCursor = page.NextCursor
            }, contentType: "application/geo+json");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return FeatureQueryProblems.Timeout(context);
        }
        catch (PostgresException exception) when (exception.SqlState is "57014" or "55P03")
        {
            return FeatureQueryProblems.Timeout(context);
        }
        catch (NpgsqlException exception) when (exception.InnerException is TimeoutException && !cancellationToken.IsCancellationRequested)
        {
            return FeatureQueryProblems.Timeout(context);
        }
        catch (NpgsqlException) when (!cancellationToken.IsCancellationRequested)
        {
            return FeatureQueryProblems.Unavailable(context);
        }
    }
}
