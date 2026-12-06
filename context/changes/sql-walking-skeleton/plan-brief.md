# SQL walking skeleton (F-01) — Plan Brief

> Full plan: `context/changes/sql-walking-skeleton/plan.md`

## What & Why

Connect the API to its database end to end before any feature needs it: SQL Server in a container locally and Azure SQL in production, with migrations deployed by the existing pipeline and the database checked by `/health`. Connecting a Container App to an Entra-only Azure SQL is the roadmap's biggest infrastructure risk. If it only surfaced in S-01 or S-02, it would block the north star.

## Starting Point

There is no data access in code. Infrastructure is an empty placeholder, and `/health` checks nothing. Azure is mostly ready:
- The Container App has a managed identity.
- The `ConnectionStrings__Default` secret uses `Active Directory Managed Identity`.
- A read/write-only database user exists for the app.

The CI identity has no database access yet, and `deploy.yml` has no migration step.

## Desired End State

- **Locally:** `docker compose up` plus `dotnet ef database update` gives a working local database.
- **Tests:** they run against a throwaway SQL Server container.
- **Startup:** the API refuses to start without a connection string.
- **`/health`:** returns 503 when the database is unreachable.
- **Production:** each merge to `main` applies pending migrations to Azure SQL in a `migrate` job before the new image goes live, and production `/health` confirms the database. The only migration is an empty `InitialCreate`. There are no business tables.

## Key Decisions Made

| Decision | Choice | Why (1 sentence) | Source |
| --- | --- | --- | --- |
| Test database | Testcontainers MsSql, one container per run (collection fixture) | Tests use the real provider and real migrations, which S-02 needs, and GitHub runners have Docker. | Plan |
| Data Protection keys | Deferred to S-01 | Identity is the only consumer, and F-01 stays "no tables". | Plan |
| CI DDL rights | Database user `gh-zgloszenia-deploy-mvp` with `db_ddladmin` + reader/writer, **created by the agent after explicit user approval** | Migrations need DDL, and the app identity must not have it. | Plan (user choice) |
| Local migrations | Manual `dotnet ef database update` (pinned local tool) | Same path as production: the API never runs DDL. | Plan |
| Production migrations | `dotnet ef migrations bundle` job before `deploy-api`, temporary runner firewall rule, `Active Directory Default` | Already designed in deployment-plan Phase 7; OIDC only, no secrets. | Prior deployment plan |
| Entra auth package | None extra: EF Core 10.0.15 → SqlClient 6.1.7 bundles Azure.Identity | Fewer moving parts, versions aligned with the other 10.0.15 packages. | Plan (verified on NuGet) |
| Startup validation vs tooling | `ValidateOnStart` guards the app, and the DbContext reads raw config | `migrations add`/`bundle` work without a connection string. | Plan |
| Health check time budget | Database check timeout 8 s < startup probe timeout 10 s (raised from 3 s before the merge, **with approval**) < smoke-test `--max-time 15` | EF retries a failed login for ~60 s, and the first Entra token plus connection may take 5–10 s. | Plan review (F1, F2) |

## Scope

**In scope:**
- EF Core in Infrastructure, `AppDbContext`, `AddInfrastructure`
- docker compose SQL Server and `.env.example`
- user-secrets and the pinned `dotnet-ef`
- the empty `InitialCreate` migration
- the database health check and the connection string startup guard
- Testcontainers-based integration tests
- the `has-pending-model-changes` CI check
- the CI database user (with approval)
- the `migrate` job
- runbook, deploy-plan, README and CLAUDE.md updates

**Out of scope:**
- business tables
- Data Protection keys (S-01)
- an Application-layer data interface
- migrations at API startup
- DDL rights for the app identity
- replica, ingress or SKU changes (the only probe change is the startup timeout, with approval)
- automated firewall-rule cleanup
- APM

## Architecture / Approach

`Api` (startup project, health check) → `Infrastructure.AddInfrastructure` → `AppDbContext` → SQL Server.
- **Locally:** SQL auth through a user-secret.
- **Production:** managed identity through the Container App secret.

Deploy graph: `test` → (`image` ∥ `migrate`) → `deploy-api` → `deploy-client`. Migrations stay additive, so an image rollback never needs a schema rollback.

## Phases at a Glance

| Phase | What it delivers | Key risk |
| --- | --- | --- |
| 1. EF Core and local SQL Server | `AppDbContext`, compose database, `dotnet-ef`, empty `InitialCreate`, README setup | Generated migration code tripping `dotnet format`; SQL Server under Rosetta |
| 2. Database health check and Testcontainers tests | Fail-fast startup, `/health` checks the database, all tests on a container, CI model check | Retry strategy making the unreachable-database test slow; user-secrets leaking into tests |
| 3. Migrations in the production pipeline | CI database user (approved), `migrate` job, docs, verified production | Entra principal resolution for the CI user; first-start probe timing in Azure |

**Prerequisites:**
- Docker Desktop on the dev machine.
- The user's `az login` as the SQL Entra admin.
- The user's explicit approval at Phase 3 for the database grant, its temporary firewall rule and the startup probe timeout.
- The user merges the PR.

**Estimated effort:** ~2–3 sessions across 3 phases.

## Open Risks & Assumptions

- `CREATE USER … FROM EXTERNAL PROVIDER` for the CI service principal is assumed to resolve as it did for the app identity. There is an `OBJECT_ID` fallback.
- The first Entra token and connection is assumed to fit within the 10 s startup probe timeout and the 8 s check timeout (estimate 5–10 s, not measured). If not, the next step is a higher `failureThreshold`, which needs approval.
- GitHub runner egress IP from `api.ipify.org` is assumed to match the IP SQL sees during the job.

## Success Criteria (Summary)

- A fresh clone reaches a working local database by following the README alone, and `dotnet test` is green anywhere Docker runs.
- A merge to `main` applies migrations to Azure SQL and deploys without manual steps, and production `/health` proves the database connection.
- No secrets are committed, the app identity has no DDL rights, and no temporary firewall rules are left behind.
