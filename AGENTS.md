# OpenGeoForge engineering instructions

Before changing this repository, read and apply:

1. [Shared engineering guide](docs/engineering/assistant-guide.md).
2. [GIS and frontend architecture rules](CLAUDE.md).
3. The relevant standards/playbooks listed in those documents.

The engineering guide adapts the applicable rules from
[`vpetukhov-wbss/ai-engineering-setups`](https://github.com/vpetukhov-wbss/ai-engineering-setups).
It is the shared delivery baseline for Codex, Copilot and Claude; the existing GIS rules
remain in `CLAUDE.md` rather than being duplicated here.

Work on one issue per branch/PR, respect its dependencies, make scoped commits and report
actual verification results. Keep user-owned changes intact. Do not mark an issue done
merely because a PR was opened. See the [capability map](docs/engineering/assistant-capability-map.md)
for the existing agents, commands and skills and how to use their instructions outside Claude.
