using GeoGateway.Api.Features.Catalog.Errors;
using GeoGateway.Api.Features.Catalog.Rules;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Catalog.Filters;

internal sealed class CatalogQueryFilter : IEndpointFilter
{
    private static readonly ValidatingRule<HttpRequest> Validation = new(new NoCatalogQueryRule());

    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var failures = Validation.Validate(context.HttpContext.Request);
        return failures.Count == 0
            ? next(context)
            : ValueTask.FromResult<object?>(CatalogProblems.InvalidRequest(context.HttpContext, "query", failures));
    }
}
