using GeoGateway.Api.Features.FeatureQueries.Pagination;
using GeoGateway.Api.Features.FeatureQueries.Requests;
using GeoGateway.Api.Features.FeatureQueries.Rules;
using GeoGateway.Api.Validation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Xunit;

namespace GeoGateway.Api.Tests.FeatureQueries;

public sealed class FeatureQueryValidationTests
{
    [Theory]
    [InlineData("")]
    [InlineData("?bbox=0,0,180,90")]
    [InlineData("?bbox=23,42,23,43")]
    [InlineData("?bbox=24,42,23,43")]
    [InlineData("?bbox=179,42,-179,43")]
    [InlineData("?bbox=-181,42,-180,43")]
    [InlineData("?bbox=23,90,24,91")]
    [InlineData("?bbox=23,42,NaN,43")]
    [InlineData("?bbox=23,42,Infinity,43")]
    [InlineData("?bbox=23,42,24")]
    [InlineData("?bbox=23,42,24,43&limit=0")]
    [InlineData("?bbox=23,42,24,43&limit=101")]
    [InlineData("?bbox=23,42,24,43&limit=-1")]
    [InlineData("?bbox=23,42,24,43&limit=1.5")]
    [InlineData("?bbox=23,42,24,43&name=%20")]
    [InlineData("?bbox=23,42,24,43&name=a%0Ab")]
    [InlineData("?bbox=23,42,24,43&cql_filter=INCLUDE")]
    [InlineData("?bbox=23,42,24,43&offset=1")]
    [InlineData("?bbox=23,42,24,43&tenant=other")]
    [InlineData("?BBOX=23,42,24,43")]
    [InlineData("?bbox=23,42,24,43&limit=1&limit=2")]
    [InlineData("?bbox=23,42,24,43&cursor=garbage")]
    public void Invalid_inputs_fail_named_rules(string query)
    {
        var result = FeatureQueryReader.Read(Input(query));
        Assert.Null(result.Query);
        Assert.NotEmpty(result.Failures);
    }

    [Theory]
    [InlineData("?bbox=23,42,24,43&limit=1")]
    [InlineData("?bbox=23,42,24,43&limit=100")]
    [InlineData("?bbox=-180,-90,-179,-89")]
    [InlineData("?bbox=179,89,180,90")]
    public void Valid_boundaries_produce_typed_queries(string query)
    {
        var result = FeatureQueryReader.Read(Input(query));
        Assert.Empty(result.Failures);
        Assert.NotNull(result.Query);
        Assert.NotNull(result.Query.Bounds);
    }

    [Fact]
    public void All_independent_rule_failures_are_reported_together()
    {
        var result = FeatureQueryReader.Read(Input("?bbox=bad&limit=0&name=%20&sql=select"));
        Assert.Null(result.Query);
        Assert.Equal(4, result.Failures.Count);
    }

    [Fact]
    public void Filters_preserve_literal_SQL_characters_and_enforce_length()
    {
        var result = FeatureQueryReader.Read(Input("?bbox=23,42,24,43&name=" + Uri.EscapeDataString("' OR 1=1 --")));
        Assert.Empty(result.Failures);
        Assert.Equal("' OR 1=1 --", result.Query?.Name);
        Assert.NotEmpty(FeatureQueryReader.Read(Input("?bbox=23,42,24,43&name=" + new string('a', 201))).Failures);
    }

    [Fact]
    public void Continuation_binds_layer_operation_bounds_limit_filter_and_location()
    {
        var query = FeatureQueryReader.Read(Input("?bbox=23,42,24,43&limit=1&name=literal")).Query!;
        var id = Guid.NewGuid();
        var cursor = FeatureCursor.Create(query, id);
        Assert.Equal(104, cursor.Length);
        Assert.True(new FeatureCursorRule().IsSatisfiedBy(query with { Cursor = cursor }));
        Assert.Equal(id, FeatureCursor.After(query with { Cursor = cursor }));
        foreach (var changed in new[]
        {
            query with { LayerId = "reference-lines" }, query with { Limit = 2 }, query with { Name = "other" },
            query with { Bounds = query.Bounds!.Value with { West = 23.1 } },
            query with { Operation = FeatureOperation.Identify, Location = new(23.5, 42.5, 100) }
        })
        {
            Assert.False(new FeatureCursorRule().IsSatisfiedBy(changed with { Cursor = cursor }));
        }
        var resumed = FeatureQueryReader.Read(Input("?bbox=23,42,24,43&limit=1&name=literal&cursor=" + cursor));
        Assert.Empty(resumed.Failures);
        Assert.Equal(id, FeatureCursor.After(resumed.Query!));
    }

    [Theory]
    [InlineData("?bbox=23,42,24,43")]
    [InlineData("?bbox=23,42,24,43&longitude=25&latitude=42.5&radiusMeters=100")]
    [InlineData("?bbox=23,42,24,43&longitude=23.5&latitude=42.5&radiusMeters=0")]
    [InlineData("?bbox=23,42,24,43&longitude=23.5&latitude=42.5&radiusMeters=501")]
    [InlineData("?bbox=23,42,24,43&longitude=NaN&latitude=42.5&radiusMeters=100")]
    public void Identify_rejects_missing_invalid_or_outside_location(string query)
    {
        Assert.NotEmpty(FeatureQueryReader.Read(Input(query, FeatureOperation.Identify)).Failures);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(500)]
    public void Identify_accepts_meter_radius_boundaries(int radius)
    {
        Assert.Empty(FeatureQueryReader.Read(Input(
            $"?bbox=23,42,24,43&longitude=23.5&latitude=42.5&radiusMeters={radius}", FeatureOperation.Identify)).Failures);
    }

    [Fact]
    public void Detail_requires_a_UUID_and_accepts_no_queries()
    {
        const string id = "00000000-0000-4000-8000-000000000001";
        Assert.Empty(FeatureQueryReader.Read(Input("", FeatureOperation.Detail, id)).Failures);
        Assert.NotEmpty(FeatureQueryReader.Read(Input("", FeatureOperation.Detail, "bad")).Failures);
        Assert.NotEmpty(FeatureQueryReader.Read(Input("?limit=1", FeatureOperation.Detail, id)).Failures);
    }

    [Fact]
    public void Vertex_budget_counts_the_entire_page_without_overflow_or_silent_truncation()
    {
        var validation = new ValidatingRule<IReadOnlyList<int>>(new PageVertexBudgetRule());
        Assert.Empty(validation.Validate([5000, 5000]));
        Assert.NotEmpty(validation.Validate([5000, 5001]));
        Assert.NotEmpty(validation.Validate([int.MaxValue, int.MaxValue]));
        Assert.Empty(validation.Validate([]));
    }

    private static FeatureQueryInput Input(string query, FeatureOperation operation = FeatureOperation.List, string? featureId = null) => new()
    {
        LayerId = "reference-points",
        Operation = operation,
        FeatureId = featureId,
        Parameters = new QueryCollection(QueryHelpers.ParseQuery(query))
    };
}
