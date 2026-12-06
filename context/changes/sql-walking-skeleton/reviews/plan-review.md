<!-- PLAN-REVIEW-REPORT -->
# Plan Review: SQL walking skeleton (F-01)

- **Plan**: context/changes/sql-walking-skeleton/plan.md
- **Mode**: Deep
- **Date**: 2026-12-06
- **Verdict**: REVISE (before triage) → SOUND (after fixes)
- **Findings**: 0 critical, 2 warnings, 3 observations

## Verdicts

| Dimension | Verdict |
|-----------|---------|
| End-State Alignment | PASS |
| Lean Execution | PASS |
| Architectural Fitness | PASS |
| Blind Spots | WARNING |
| Plan Completeness | WARNING |

## Grounding
12/12 paths ✓ (the new files `.config/dotnet-tools.json` and `docker-compose.yml` are correctly absent), 6/6 symbols ✓, 5/5 package versions ✓ (EF Core SqlServer 10.0.15 → SqlClient 6.1.7 with Azure.Identity 1.17.1; Testcontainers.MsSql 4.17.0 is the latest), brief↔plan ✓.

Verified and correct:
- `UseSetting` precedence in `WebApplicationFactory`: values reach the app as command-line args, so they win over user-secrets, and a per-test override wins over the factory.
- EF design-time tools work with a null connection string.
- `ed943472-…` is the service principal's object id, the right value for `WITH OBJECT_ID`.
- The Progress section is well formed.

## Findings

### F1 — The database health check has no time limit

- **Severity**: ⚠️ WARNING
- **Impact**: 🔎 MEDIUM — real tradeoff; pause to reason through it
- **Dimension**: Blind Spots
- **Location**: Phase 2 §2; Critical Implementation Details
- **Detail**: `AddDbContextCheck` calls `CanConnectAsync`. In EF Core release/10.0, `SqlServerDatabaseCreator.ExistsAsync` retries errors 18456 (login failed), -2 and 233 for up to 1 minute. That runs inside `EnableRetryOnFailure`, which adds about 56 s for transient errors. The health check registration has no timeout by default. If the managed identity can't log in (18456), `/health` hangs about 60 s. The deploy smoke test (`curl --retry 12`, no `--max-time`) would then take about 14 minutes to reach the rollback. The port-1 test gets error 10061, which EF doesn't retry, so it doesn't cover this.
- **Fix**: an 8 s timeout on the `database` registration, `--max-time` on the smoke-test curl, and a wrong-password test that expects 503 within the limit.
  - Strength: failures answer in seconds, and the test covers an error that EF actually retries.
  - Tradeoff: a limit that is too short cuts off a slow first connection (F2).
  - Confidence: HIGH — checked in the EF and HealthChecks source.
  - Blind spot: not verified whether cancelling the check also stops the token fetch.
- **Decision**: FIXED (Fix in plan). The time budget is check 8 s < startup probe 10 s < curl `--max-time 15`.

### F2 — The cold-start estimate contradicts the prior design

- **Severity**: ⚠️ WARNING
- **Impact**: 🔎 MEDIUM — real tradeoff; pause to reason through it
- **Dimension**: Blind Spots
- **Location**: Critical Implementation Details; Migration Notes; What We're NOT Doing
- **Detail**: deployment-plan.md Phase 7 says the first Entra token plus connection can take 5–10 s and calls for a higher startup probe tolerance. The plan assumed it would take under 3 s, without a measurement, and kept the probe change as a contingency for after a failed deploy.
- **Fix A ⭐ Recommended**: raise the startup probe `timeoutSeconds` to 10 before the merge, with the approval asked together with the database grant.
  - Strength: matches the earlier decision, and the first deploy has headroom.
  - Tradeoff: changes production config based on an estimate.
  - Confidence: MED — the estimate was not measured.
  - Blind spot: Container Apps' rules for timeout vs period are not checked.
- **Fix B**: keep the contingency, with concrete values and commands written now.
  - Strength: no production change unless it is needed.
  - Tradeoff: if the estimate is right, the first deploy fails and needs a second approval and run.
  - Confidence: MED.
  - Blind spot: same as Fix A.
- **Decision**: FIXED (Fix A). Added as Phase 3 change 4 and Progress row 3.9.

### F3 — ApiFactory contract misses two test-harness pitfalls

- **Severity**: 💡 OBSERVATION
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Plan Completeness
- **Location**: Phase 2 §3
- **Detail**: Testcontainers MsSql connects to `master` by default. `WebApplicationFactory`'s `ValueTask DisposeAsync()` clashes with xUnit 2's `IAsyncLifetime.DisposeAsync()` (CS0738).
- **Fix**: set `InitialCatalog` before `MigrateAsync`, and implement `Task IAsyncLifetime.DisposeAsync()` explicitly.
- **Decision**: FIXED (Fix in plan)

### F4 — The formatting rule for generated migrations is still undecided

- **Severity**: 💡 OBSERVATION
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Plan Completeness
- **Location**: Critical Implementation Details ("Pick one")
- **Detail**: the implementer had to choose between `generated_code` in `.editorconfig` and a manual `dotnet format` after each `migrations add`.
- **Fix**: `[**/Persistence/Migrations/*.cs] generated_code = true` in `.editorconfig`.
- **Decision**: FIXED (Fix in plan)

### F5 — Two Phase 3 "Automated" checks can't run without a person

- **Severity**: 💡 OBSERVATION
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Plan Completeness
- **Location**: Phase 3 Success Criteria (3.1, 3.3, 3.9)
- **Detail**: 3.1 and 3.9 need approval and a write to Azure. 3.3 had no command.
- **Fix**: mark 3.1 and 3.9 as needing approval, and give 3.3 a runnable `ruby -ryaml` check of the job graph.
- **Decision**: FIXED (Fix in plan)
