using GeoGateway.Api.Features.Layers.Rules;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Layers;

internal sealed class CatalogueQueryFilter : IEndpointFilter
{
    private static readonly ValidatingRule<HttpRequest> Validation = new(new NoCatalogueQueryRule());

    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var failures = Validation.Validate(context.HttpContext.Request);
        return failures.Count == 0
            ? next(context)
            : ValueTask.FromResult<object?>(CatalogueProblems.InvalidRequest(context.HttpContext, "query", failures));
    }
}
