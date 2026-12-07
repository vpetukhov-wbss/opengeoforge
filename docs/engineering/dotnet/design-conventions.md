# OpenGeoForge C# design conventions

These are explicit project requirements requested by the user on **2026-12-07**, applied
together with the source-linked .NET rules. The numeric parameter limit is a project
requirement, not a quotation attributed to the upstream setup.

## Cohesive folders

Group code by the capability it changes. Catalog code lives under `Features/Catalog`,
with `Endpoints`, `Rules`, `Filters` and `Errors` when those roles have concrete code.
Catalog transport types live under `OpenGeoForge.Contracts/Catalog/Models` and `Responses`.
Tests follow the same domain ownership. Keep one meaningful type per file and namespaces
aligned with folders. Shared HTTP/OpenAPI and generic validation code retain their own
boundaries; avoid generic Helpers/Utils/Common dumping grounds.

## Parameter models and construction

Owned methods and constructors accept **at most three primitive/scalar parameters**.
Scalars include strings, booleans, numbers, enums, IDs and date/time values. A longer
cohesive request uses an immutable `record` or `readonly record struct` parameter model.
Keep injected dependencies and `CancellationToken` explicit; they are not scalar data.

For larger transport models, use `required init` properties and named initialization.
Do not move a long primitive list into a factory or positional record constructor. Avoid
positional boolean groups such as `new(true, false, false, false)`; their meaning must be
visible at the construction site. Choose a record struct for a small immutable value
such as an extent; a record class suits larger metadata/response models. Do not create a
value-object hierarchy for every unrelated string just to reduce an argument count.

```csharp
var bounds = new LayerBounds
{
    West = 23.3199,
    South = 42.6962,
    East = 23.3239,
    North = 42.6992
};
```

Use framework overloads accepting their cohesive options/ProblemDetails object when a
call would otherwise contain a long scalar list. External interface signatures cannot be
rewritten, but project-owned wrappers must not repeat long primitive argument chains.

Continue using named `IValidationRule<T>` implementations composed through
`ValidatingRule<T>`. Data shape/schema annotations do not replace runtime validation rules.

Before opening a PR, inspect changed method/constructor signatures, construction sites,
folder ownership and serialization boundaries. Run the existing API/OpenAPI/generated-client
checks when models change; report any source-level API migration separately from HTTP behavior.
