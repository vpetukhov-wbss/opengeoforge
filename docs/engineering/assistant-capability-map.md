# Assistant capability map

The existing `.claude` resources remain the source material. This change adds portable
entrypoints, not a claim that every assistant implements the same agent runtime.

| Resource | Claude | Copilot / Codex |
| --- | --- | --- |
| Product/GIS rules | `CLAUDE.md` | Explicitly required by both repository entrypoints |
| Shared delivery baseline | Linked from `CLAUDE.md` | `AGENTS.md` / `.github/copilot-instructions.md` link the same guide |
| Source .NET/C# rules | Original path-scoped rules | [Mandatory .NET read order](dotnet/README.md) loads reviewed local copies explicitly; [project conventions](dotnet/design-conventions.md) include domain folders and the three-scalar parameter limit |
| Role prompts below | Existing `.claude/agents` files | Read the role prompt as task context; native agent invocation depends on the client |
| Playbooks below | Existing `.claude/skills` files | Read the applicable `SKILL.md` and follow its checklist explicitly |
| Review commands below | Existing slash-command files | Read the command file; do not assume slash-command compatibility |

## Retained role prompts

| Role | Source | When to use |
| --- | --- | --- |
| Platform architect | [geoserver-platform-architect](../../.claude/agents/geoserver-platform-architect.md) | Architecture, GeoServer, deployment and production readiness |
| Geometry specialist | [geometry-interoperability-specialist](../../.claude/agents/geometry-interoperability-specialist.md) | CRS, GeoJSON/Esri, ring topology and conversion loss |
| Headless API specialist | [headless-api-specialist](../../.claude/agents/headless-api-specialist.md) | Public contracts and frontend-independent backend behavior |
| React/Expo specialist | [react-expo-frontend-specialist](../../.claude/agents/react-expo-frontend-specialist.md) | Web/native clients and platform-specific map adapters |

## Retained skills

| Playbook | Source |
| --- | --- |
| Production GIS platform | [geoserver-production-platform](../../.claude/skills/geoserver-production-platform/SKILL.md) |
| Geometry interoperability | [geometry-interoperability](../../.claude/skills/geometry-interoperability/SKILL.md) |
| Headless API | [headless-api](../../.claude/skills/headless-api/SKILL.md) |
| React/Expo frontend | [react-expo-frontend](../../.claude/skills/react-expo-frontend/SKILL.md) |
| Native mobile GIS | [mobile-gis](../../.claude/skills/mobile-gis/SKILL.md) |

## Retained review/planning commands

| Command | Source |
| --- | --- |
| Frontend review | [gis-frontend-review](../../.claude/commands/gis-frontend-review.md) |
| Headless API review | [gis-headless-api-review](../../.claude/commands/gis-headless-api-review.md) |
| Interoperability review | [gis-interoperability-review](../../.claude/commands/gis-interoperability-review.md) |
| Mobile review | [gis-mobile-review](../../.claude/commands/gis-mobile-review.md) |
| Platform plan | [gis-platform-plan](../../.claude/commands/gis-platform-plan.md) |
| Production readiness | [gis-platform-production-check](../../.claude/commands/gis-platform-production-check.md) |

## Explicit limits

Agent tool names/permissions are runtime-specific; reading a prompt does not install its
tools, create a delegated worker or grant more access. When a role cannot be invoked
natively, use its applicable checklist directly and report that limitation honestly.
Do not claim independent review when the implementation author performed the review.

Chat history, personal memory, authenticated MCP connections and IDE/account settings
are not contained in these files and are not automatically transferred. Never commit
chat-history dumps, personal data or authentication material to simulate migration.
Any later native agent/skill packaging must preserve these sources and be verified in
the actual target client. This PR changes no global setup, runtime hooks or permissions.
