---
paths:
  - "**/*.cs"
  - "**/*.csproj"
  - "**/*.sln"
  - "**/*.slnx"
  - "**/global.json"
---
# C#/.NET focused rules
- Follow pinned target framework and LangVersion from repository; .NET 10 supports C# 14, but never silently upgrade a repo.
- Prefer nullable enabled, analyzers, explicit access modifiers where idiomatic, file-scoped namespaces; one public application/domain type per file.
- Use `sealed` only with intent; records for immutable value semantics; `required`/constructors to protect construction invariants.
- Avoid premature Span<T>, pooling, reflection, allocations micro-optimizations. Measure hotspots first.
- Async I/O all the way, cancellation propagation, no `.Result`, `.Wait()` or `async void` except event handlers; never fire-and-forget without owned lifetime/error handling. For exception cases, bounded fanout, EF Core concurrency, background work and UI continuation rules, read `knowledge/ASYNC_AWAIT_CONCURRENCY.md` and `.claude/rules/dotnet-async-concurrency.md`.
- For cross-instance work, do not confuse process-local `SemaphoreSlim` with distributed exclusivity; inspect `knowledge/DISTRIBUTED_LOCKING.md` and `.claude/rules/dotnet-distributed-locking.md`. A lease alone is not exactly-once.
- DI lifetimes carefully: no scoped dependency captured by singleton. Prefer constructor injection.
- Domain invariants live at the boundary of state change; distinguish validation of user input from business invariants.
- Errors are explicit: domain result for expected outcomes when suitable, exceptions for unexpected faults; stable HTTP ProblemDetails mapping.
- When touching production code, add focused tests for behavior and failure cases; keep diff scoped.
