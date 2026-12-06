<!-- IMPL-REVIEW-REPORT -->
# Implementation Review: SQL walking skeleton (F-01)

- **Plan**: context/changes/sql-walking-skeleton/plan.md
- **Scope**: Full plan
- **Reviewed phases**: 1, 2, 3
- **Date**: 2026-12-06
- **Verdict**: NEEDS ATTENTION
- **Findings**: 0 critical, 3 warnings, 7 observations

Diff reviewed: `2048d86^..c6705ea` (PRs #36, #37, #38), files read as of `c6705ea`; `.claude/**` (commit fd3f9fa, 10x tooling) excluded. Every finding was also checked on current `main` (`fee0d04`): all are still present there. Automated criteria re-run on 2026-12-06: deploy job graph (test → image ∥ migrate → deploy-api → deploy-client), migrations bundle builds as in the job, `docker compose config` valid and the container healthy, health and startup-guard tests 5/5, Azure SQL firewall holds only `AllowAzureServices`, startup probe `timeoutSeconds` 10 (readiness 3), PR CI green on 2339ca3 and 129a0dd.

## Verdicts

| Dimension | Verdict |
|-----------|---------|
| Plan Adherence | WARNING |
| Scope Discipline | PASS |
| Safety & Quality | WARNING |
| Architecture | PASS |
| Pattern Consistency | PASS |
| Success Criteria | PASS |

Notes: every contract in the three phases matches the code and pipeline. Extras (`efbundle` in `.gitignore`, the 503 row in the README endpoints table, extra runbook diagnoses for 40615 and `AuthorizationFailed`, `--max-time 10` on the runner-IP curl) are benign. "What We're NOT Doing" holds: no `Migrate` call outside tests, no DDL for the app identity, no replica/ingress/SKU change, no Data Protection, no Application interface over `AppDbContext`.

## Findings

### F1 — Firewall-rule cleanup can leave the rule open and still pass

- **Severity**: ⚠️ WARNING
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Safety & Quality
- **Location**: .github/workflows/deploy.yml:148-156 (migrate job at :93)
- **Detail**: The cleanup runs `firewall-rule show … 2>/dev/null` and treats any failure as "no rule". An expired az token, throttling or a network error therefore prints "No firewall rule … to delete" and exits 0, with stderr hidden. No job has `timeout-minutes`, so a hanging `./efbundle` (stuck token, blocked connection) runs up to GitHub's 360-minute default, after which the cleanup may run with stale credentials and silently leave `gh-<run>` open. Nothing would report it; the runbook only covers cancelled runs.
- **Fix**: Add `timeout-minutes: 15` to `migrate` (and `deploy-api`), and in the cleanup treat only `ResourceNotFound` as "no rule": run `delete` and fail the step on any other error.
- **Decision**: SKIPPED

### F2 — Local SQL Server sa port is open on every network interface

- **Severity**: ⚠️ WARNING
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Safety & Quality
- **Location**: docker-compose.yml:13
- **Detail**: `"1433:1433"` binds to 0.0.0.0. On a laptop on shared or public Wi-Fi, `sa` with a user-chosen password is reachable from the network (on Linux, Docker's iptables rules also bypass ufw). The README connection string already uses `localhost`.
- **Fix**: Bind to loopback: `"127.0.0.1:1433:1433"`.
- **Decision**: FIXED — `docker-compose.yml` binds `127.0.0.1:1433:1433`

### F3 — Plan and runbook don't list the restore step added by a2b773d

- **Severity**: ⚠️ WARNING
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Plan Adherence
- **Location**: context/deployment/runbook.md:37; context/changes/sql-walking-skeleton/plan.md:316-324; context/changes/deployment/deployment-plan.md:333
- **Detail**: `dotnet ef migrations bundle` builds without restoring, so the first post-merge Deploy (run 47600882666) failed with NETSDK1004 on a fresh runner. a2b773d added `dotnet restore src/ZgloszeniaWspolnoty.Api` to the `migrate` job (`deploy.yml:114-117`), and the code is correct, but the runbook's "Steps" line (operator-facing), the plan's Phase 3 step list and the deployment-plan sketch still go straight from `dotnet tool restore` to the bundle. Criterion 3.2 ("bundle builds locally exactly as the job builds it") ran on an already restored checkout, so it couldn't catch this. Also stale: deployment-plan Phase 7 still says "Production verification follows the merge of that change's PR".
- **Fix**: Add the restore step to the runbook "Steps" line and a deviation note to plan Phase 3 change 2; refresh the stale deployment-plan sentence. Candidate lesson: a local check of a CI step on a warm checkout doesn't prove a fresh runner.
- **Decision**: FIXED — runbook "Steps" line and local bundle snippet include `dotnet restore`; plan Phase 3 change 2 has a deviation note; deployment-plan sketch updated and the stale verification sentence replaced

### F4 — Readiness probe timeout is shorter than the database check

- **Severity**: 💡 OBSERVATION
- **Impact**: 🔎 MEDIUM — real tradeoff; pause to reason through it
- **Dimension**: Safety & Quality
- **Location**: infra/azure/containerapp.probes.yaml:17-23; src/ZgloszeniaWspolnoty.Api/Program.cs (database check Timeout 8 s)
- **Detail**: The plan kept the readiness timeout at 3 s on purpose (warm pool after startup). With 0–1 replicas, three consecutive `/health` calls slower than 3 s (Basic DTU throttling, a pooled connection reopened with a fresh Entra token, cross-region latency) mark the only replica unready, and the whole API, `/api/auth` included, answers 503 until it recovers.
- **Fix A ⭐ Recommended**: Raise the readiness `timeoutSeconds` to 10 (above the 8 s check), with the user's approval, in the live app and `containerapp.probes.yaml`.
  - Strength: Every outer timeout then sits above the check, the same rule the plan applied to the startup probe and the smoke test.
  - Tradeoff: A really stuck replica is noticed a few seconds later.
  - Confidence: MED — no readiness failures have been observed yet; this is preventive.
  - Blind spot: Actual `/health` latency distribution in production is unmeasured.
- **Fix B**: Keep 3 s and record the trade-off in the runbook, revisiting if logs show readiness failures.
  - Strength: No Azure change.
  - Tradeoff: The first evidence may be a user-visible outage.
  - Confidence: HIGH — behaviour is understood.
  - Blind spot: Same as A.
- **Decision**: FIXED via Fix A — readiness `timeoutSeconds` 10 applied to the live app with approval (revision `--0000011` Healthy, all 5 secrets kept) and in `containerapp.probes.yaml`; runbook and deploy-plan updated

### F5 — CI identity can read all production data

- **Severity**: 💡 OBSERVATION
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Safety & Quality
- **Location**: infra/azure/sql/ci-migrations-user.sql:19-20
- **Detail**: Besides `db_ddladmin`, the CI app gets `db_datareader` and `db_datawriter`, so it can read resident data (personal data). Writing `__EFMigrationsHistory` and future data migrations need write rights; reading every table is wider than needed. The same app is Contributor on the resource group, which in practice can reassign the SQL Entra admin, so the added risk is small.
- **Fix**: Record the trade-off in the runbook (CI database user section), or drop `db_datareader` until a data migration needs it.
- **Decision**: FIXED — trade-off recorded in the runbook (CI database user section); roles unchanged

### F6 — Runner IP from a third-party service is used without validation

- **Severity**: 💡 OBSERVATION
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Safety & Quality
- **Location**: .github/workflows/deploy.yml:135
- **Detail**: `IP=$(curl -sf --max-time 10 https://api.ipify.org)` goes straight into the firewall rule. An odd or compromised response would open the server to another address (not exploitable alone, since the server is Entra-only).
- **Fix**: Validate `$IP` against an IPv4 pattern and fail the step otherwise.
- **Decision**: SKIPPED

### F7 — SQL Server image tag floats

- **Severity**: 💡 OBSERVATION
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Safety & Quality
- **Location**: docker-compose.yml:6; tests/ZgloszeniaWspolnoty.Api.IntegrationTests/ApiFactory.cs:17
- **Detail**: `mssql/server:2022-latest` can change test behaviour or break `/opt/mssql-tools18` (used by the compose healthcheck) with a new cumulative update and no commit.
- **Fix**: Pin one CU tag (e.g. `2022-CU<n>-ubuntu-22.04`) in both places.
- **Decision**: FIXED + ACCEPTED-AS-RULE: Floating SQL Server image tag in compose and tests — pinned `2022-CU27-GDR2-ubuntu-22.04` (same digest as `2022-latest` on 2026-12-06) in docker-compose.yml and ApiFactory; integration tests 30/30

### F8 — Cancelling a deploy skips the image rollback

- **Severity**: 💡 OBSERVATION
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Safety & Quality
- **Location**: .github/workflows/deploy.yml:208
- **Detail**: Pre-existing (this change only touched the smoke-test curl). `if: failure() && env.PREV != ''` doesn't run on cancellation, so cancelling during the smoke test leaves the new, unverified image live.
- **Fix**: `if: (failure() || cancelled()) && env.PREV != ''`.
- **Decision**: FIXED — rollback step runs on `(failure() || cancelled()) && env.PREV != ''`

### F9 — Docs don't say that tests need Docker

- **Severity**: 💡 OBSERVATION
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Safety & Quality
- **Location**: README.md ("Testy", "Wymagania")
- **Detail**: Since Phase 2, `dotnet test` starts a SQL Server container through Testcontainers, so Docker must be running; "Wymagania" mentions Docker only for the local database, and "Testy" doesn't mention it at all.
- **Fix**: One sentence in README "Testy" (and "Wymagania"): integration tests need a running Docker and share one SQL Server container.
- **Decision**: FIXED — README "Wymagania" and "Testy" say integration tests need a running Docker and share one Testcontainers SQL Server

### F10 — ApiFactory disposes the container before the test hosts

- **Severity**: 💡 OBSERVATION
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Safety & Quality
- **Location**: tests/ZgloszeniaWspolnoty.Api.IntegrationTests/ApiFactory.cs:44-48
- **Detail**: `IAsyncLifetime.DisposeAsync` disposes the SQL container first and `base.DisposeAsync()` (the hosts) second, so background services still running during host shutdown would hit a dead database and log noisy errors.
- **Fix**: Call `base.DisposeAsync()` first, then dispose the container.
- **Decision**: FIXED — `ApiFactory` disposes the hosts (`base.DisposeAsync()`) before the container
