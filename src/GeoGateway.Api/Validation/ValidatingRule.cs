namespace GeoGateway.Api.Validation;

internal sealed class ValidatingRule<T>
{
    private readonly IValidationRule<T>[] rules;

    internal ValidatingRule(params IValidationRule<T>[] rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (rules.Length == 0 || rules.Any(static rule => rule is null))
        {
            throw new ArgumentException("At least one non-null validation rule is required.", nameof(rules));
        }

        this.rules = rules.ToArray();
    }

    internal IReadOnlyList<string> Validate(T value) => rules
        .Where(rule => !rule.IsSatisfiedBy(value))
        .Select(static rule => rule.ErrorMessage)
        .ToArray();
}
