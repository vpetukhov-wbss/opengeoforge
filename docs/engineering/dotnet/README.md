# Required .NET rules for Codex, Copilot and Claude

The authoritative .NET setup is [ai-engineering-setups/setups/dotnet](https://github.com/vpetukhov-wbss/ai-engineering-setups/tree/f0031037cd96d37d1dbaea95e310be0438fe1443/setups/dotnet),
reviewed against upstream `main` on **2026-12-07**. The source commit remains
`f0031037cd96d37d1dbaea95e310be0438fe1443`. The files under `upstream/` are reviewed,
unchanged copies of the original sources, available even without a connector/network.

Codex does not automatically apply Claude's path-scoped rules. `AGENTS.md` explicitly
requires this read order; Copilot and Claude use the shared engineering guide. Reading
only a source link or a condensed summary does not apply the detailed rules.

| Work | Required local source |
| --- | --- |
| Every C# implementation/refactor | [Operating contract](upstream/CLAUDE.md), [C# rules](upstream/.claude/rules/dotnet-csharp.md), [C# playbook](upstream/knowledge/DOTNET_CSHARP.md), [project conventions](design-conventions.md) |
| Async I/O, cancellation, parallel work | [Async rules](upstream/.claude/rules/dotnet-async-concurrency.md), [full async playbook](upstream/knowledge/ASYNC_AWAIT_CONCURRENCY.md) |
| Test changes | [Testing rules](upstream/.claude/rules/tests.md) |
| New/changed boundaries or significant design | [Architecture playbook](upstream/knowledge/ARCHITECTURE_PLAYBOOK.md) |

The upstream template's project-fact placeholders are filled by the actual repository:
.NET 10/C# 14 and exact SDK/packages from the project files, PostGIS as canonical storage,
private GeoServer/GWC, and an optional React/Expo client. Local GIS/domain rules and the
user's scope take precedence; the upstream Blazor/MAUI profiles do not change this stack.

The setup's other on-demand references remain available at the same pinned upstream tree.
Before a task needs EF, API security, distributed coordination or another unlisted profile,
read its applicable source explicitly and review whether a local copy is needed. This is
not an installation of Claude agents, hooks, settings, global permissions or MCP credentials.
Use the [capability map](../assistant-capability-map.md) for existing project GIS playbooks.

For review, inspect behavior/security/data risks first, verify concrete findings, review
folder ownership and method/constructor arguments, then run appropriate checks. A self-review
is not an independent review. The [upstream review checklist](https://github.com/vpetukhov-wbss/ai-engineering-setups/blob/f0031037cd96d37d1dbaea95e310be0438fe1443/setups/dotnet/.claude/skills/code-review/SKILL.md)
and [simplification checklist](https://github.com/vpetukhov-wbss/ai-engineering-setups/blob/f0031037cd96d37d1dbaea95e310be0438fe1443/setups/dotnet/.claude/skills/simplify-design/SKILL.md)
describe the source workflow. Any later source refresh must inspect changes and update the
reviewed revision together; do not modify vendored source text to hide project additions.
