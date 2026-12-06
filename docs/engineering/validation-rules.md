# Composable validation rules

Gateway validation conditions live in named `IValidationRule<T>` implementations. Each
rule owns its predicate and error message. `ValidatingRule<T>` accepts one rule, several
rules or an array of rules and returns every failure in registration order. All rules must
pass for the value to be valid. Empty compositions and null rules are rejected on creation.

```csharp
var oneRule = new ValidatingRule<GatewayOptions>(new RequiredServiceNameRule());

var severalRules = new ValidatingRule<GatewayOptions>(
    new RequiredServiceNameRule(),
    new ServiceNameLengthRule());

IValidationRule<GatewayOptions>[] rules =
    [new RequiredServiceNameRule(), new ServiceNameLengthRule()];
var fromCollection = new ValidatingRule<GatewayOptions>(rules);

IReadOnlyList<string> failures = severalRules.Validate(options);
```

The validator snapshots the rule collection; rules should be stateless and safe for reuse.
Keep concrete rules beside the feature or configuration they validate. Required-value and
maximum-length checks are separate rules, so a 65-character whitespace-only service name
reports both failures. A null name fails the required rule; the length rule only constrains
values that have a length. Valid service names retain the existing 1–64 character behavior.

`RuleOptionsValidator<T>` adapts the same composition to ASP.NET Core's `IValidateOptions<T>`.
Register each typed rule in DI, then register the adapter for that options type:

```csharp
services.AddSingleton<IValidationRule<GatewayOptions>, RequiredServiceNameRule>();
services.AddSingleton<IValidationRule<GatewayOptions>, ServiceNameLengthRule>();
services.AddSingleton<IValidateOptions<GatewayOptions>, RuleOptionsValidator<GatewayOptions>>();
services.AddOptions<GatewayOptions>()
    .BindConfiguration(GatewayOptions.SectionName)
    .ValidateOnStart();
```

The registered constraints apply to every named instance of that options type. Startup
still fails through `OptionsValidationException`, now with an individual diagnostic per
failed rule. The registration contains no service-name business predicate. No HTTP, database,
geometry, cache or authorization behavior changes, and no validation package is added.

These are application-internal types. Tests exercise actual service-name rules, single and
multiple composition, all-failure reporting, rejected empty/null composition, and application
startup at the 1/64/65-character boundaries. Additional validations should reuse the pattern
and provide concrete feature rules; boolean-expression DSLs are not required.
