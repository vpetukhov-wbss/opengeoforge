using GeoGateway.Api.Features.FeatureQueries.Data;
using GeoGateway.Api.Features.FeatureQueries.Requests;
using Npgsql;
using Xunit;

namespace GeoGateway.Api.Tests.FeatureQueries;

public sealed class FeatureQuerySqlTests
{
    [Fact]
    public async Task All_filter_and_spatial_values_remain_parameters()
    {
        await using var dataSource = NpgsqlDataSource.Create("Host=localhost;Username=unused;Database=unused");
        var query = new FeatureQuery
        {
            LayerId = "reference-points",
            Operation = FeatureOperation.Identify,
            Limit = 100,
            Bounds = new() { West = 23, South = 42, East = 24, North = 43 },
            Location = new(23.5, 42.5, 500),
            Name = "' OR 1=1 --"
        };
        await using var command = FeatureQuerySql.Create(dataSource, query);
        Assert.DoesNotContain(query.Name, command.CommandText);
        Assert.Equal(query.Name, command.Parameters["name"].Value);
        Assert.Equal(101, command.Parameters["take"].Value);
        Assert.Equal(10000, command.Parameters["vertices"].Value);
        Assert.Equal(3, command.CommandTimeout);
        Assert.Contains("api_reference.reference_points", command.CommandText);
        Assert.Contains("ST_Transform(geom,4326)", command.CommandText);
        Assert.Contains("ST_DWithin(geom::public.geography", command.CommandText);
    }

    [Fact]
    public async Task Arbitrary_layer_names_never_become_SQL_identifiers()
    {
        await using var dataSource = NpgsqlDataSource.Create("Host=localhost;Username=unused;Database=unused");
        Assert.Throws<InvalidOperationException>(() => FeatureQuerySql.Create(dataSource, new FeatureQuery
        {
            LayerId = "features.reference_points; DROP TABLE features.reference_points",
            Operation = FeatureOperation.Detail,
            Limit = 1,
            FeatureId = Guid.NewGuid()
        }));
    }
}
