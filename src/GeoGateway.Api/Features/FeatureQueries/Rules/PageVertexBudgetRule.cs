using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.FeatureQueries.Rules;

internal sealed class PageVertexBudgetRule : IValidationRule<IReadOnlyList<int>>
{
    internal const int MaximumVertices = 10000;
    public string ErrorMessage => "The page exceeds 10000 geometry vertices; reduce limit or narrow bbox/filter. Geometry is never simplified or silently dropped.";

    public bool IsSatisfiedBy(IReadOnlyList<int> value) => value.Sum(static count => (long)count) <= MaximumVertices;
}
