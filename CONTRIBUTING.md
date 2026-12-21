# Contributing

For a change that affects an API, database schema or deployment boundary, start with an issue. Small corrections can go directly to a pull request.

## Local workflow

1. Read [AGENTS.md](AGENTS.md) and the [engineering conventions](docs/engineering/assistant-guide.md).
2. Branch from `main` and document any dependency on another open PR.
3. Keep changes feature-focused. Use the existing .NET slices, generated API contracts and named validation rules; follow the [GIS principles](docs/architecture/principles.md).
4. Run `bash scripts/quality-gate.sh` for backend work. Use the [CI guide](docs/engineering/ci-gates.md) for stack, API and browser checks.

Use imperative commit messages and describe the actual behavior change in the PR. Include commands and results, any migrations or rollback requirements, and before/after screenshots for visible changes. Keep credentials and real private datasets out of commits, test artifacts and logs.

Record material architectural decisions in [`docs/architecture/decisions/`](docs/architecture/decisions/). Do not merge a PR with unresolved acceptance criteria or failing relevant checks.

Contributions are licensed under [Apache-2.0](LICENSE). Report suspected vulnerabilities through the [security policy](SECURITY.md).
