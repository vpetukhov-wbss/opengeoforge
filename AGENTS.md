# OpenGeoForge engineering instructions

Before changing this repository, read and apply:

1. [Shared engineering guide](docs/engineering/assistant-guide.md).
2. [Required .NET/Codex read order and source rules](docs/engineering/dotnet/README.md).
3. [GIS and frontend architecture rules](CLAUDE.md).
4. The relevant standards/playbooks listed in those documents.

For every C# edit, explicitly read the local upstream operating contract, C# rules and
C# playbook linked in the .NET read order. Claude path-scoped rules are not assumed to
auto-load in Codex. Apply the project's [design conventions](docs/engineering/dotnet/design-conventions.md):
domain folders such as `Catalog`, one meaningful type per file, at most three primitive/scalar
parameters per owned method/constructor, and cohesive immutable record parameter objects
with named initialization when that limit would be exceeded. Preserve composed validation rules.

The engineering guide adapts the applicable rules from
[`vpetukhov-wbss/ai-engineering-setups`](https://github.com/vpetukhov-wbss/ai-engineering-setups).
It is the shared delivery baseline for Codex, Copilot and Claude; the existing GIS rules
remain in `CLAUDE.md` rather than being duplicated here.

Work on one issue per branch/PR, respect its dependencies, make scoped commits and report
actual verification results. Keep user-owned changes intact. Do not mark an issue done
merely because a PR was opened. See the [capability map](docs/engineering/assistant-capability-map.md)
for the existing agents, commands and skills and how to use their instructions outside Claude.
