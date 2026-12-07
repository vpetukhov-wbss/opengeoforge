# OpenGeoForge repository instructions

Read and follow [the shared engineering guide](../docs/engineering/assistant-guide.md)
and [CLAUDE.md](../CLAUDE.md) before implementing or reviewing changes. Those files hold
the maintained delivery and GIS rules; this entrypoint deliberately does not duplicate them.

Also follow the [.NET read order](../docs/engineering/dotnet/README.md) and
[project design conventions](../docs/engineering/dotnet/design-conventions.md), including
domain folders and immutable parameter models instead of more than three primitive/scalar arguments.

Use the [capability map](../docs/engineering/assistant-capability-map.md) to find existing
role prompts, review commands and playbooks. Read the relevant source files explicitly
when they are not available through the current client's native agent/skill interface.
Do not assume that Claude tool declarations, slash commands, chat history or MCP
configuration transfer automatically to Copilot.

Implement one issue per branch/PR. Preserve the chosen .NET / PostGIS / private GeoServer
architecture and React/Expo platform boundaries. Inspect current source and version pins,
keep changes focused, run relevant checks and describe their actual results. Do not merge,
deploy, rotate credentials or widen tool permissions unless the user authorized that action.
