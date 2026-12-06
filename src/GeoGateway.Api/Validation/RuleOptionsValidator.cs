using Microsoft.Extensions.Options;

namespace GeoGateway.Api.Validation;

internal sealed class RuleOptionsValidator<T>(IEnumerable<IValidationRule<T>> rules) : IValidateOptions<T>
    where T : class
{
    private readonly ValidatingRule<T> validation = new(rules.ToArray());

    public ValidateOptionsResult Validate(string? name, T options)
    {
        var failures = validation.Validate(options);
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
