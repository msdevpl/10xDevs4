# SQL walking skeleton (F-01) Implementation Plan

## Overview

Connect the API to a database end to end. Locally it talks to SQL Server 2022 in a docker compose container. In production it talks to Azure SQL with the Container App's managed identity. EF Core migrations run through a new `migrate` job in `deploy.yml`, and `GET /health` reports the database as part of readiness. There are no business tables: the only migration is an empty `InitialCreate`, which proves that the path from laptop through CI to Azure SQL works before S-01 (accounts) and S-02 (tickets) depend on it. Roadmap item F-01, GitHub issue #17.

## Current State Analysis

- **No data access in code.** `src/ZgloszeniaWspolnoty.Infrastructure` contains only `Class1.cs`, and its csproj references Application and nothing else. The repo has no EF Core package, no `DbContext`, no migrations, no `docker-compose.yml` and no local tool manifest (`.config/dotnet-tools.json`).
- **`/health` has no dependency checks.** `Program.cs:15` calls `AddHealthChecks()`, with a comment saying the database check belongs there. `/health` returns plain `Healthy`/`Unhealthy` (`Program.cs:76`). The client's `ApiStatusAlert` and the Container Apps probes (`infra/azure/containerapp.probes.yaml`: startup 10×3 s with a 3 s timeout, readiness every 10 s) both use it.
- **Integration tests assume there is no database.** Every class in `tests/ZgloszeniaWspolnoty.Api.IntegrationTests` uses `IClassFixture<WebApplicationFactory<Program>>`. `HealthEndpointTests.cs:16-17` expects 200 `Healthy`. `WeatherHubTests` and `ForwardedHeadersTests` customise the host with `WithWebHostBuilder`/`UseSetting`.
- **Azure is mostly ready.** Per `context/changes/deployment/deployment-plan.md` Phase 5–6 and `context/deployment/deploy-plan.md:30-39`:
  - The Container App has a system-assigned identity.
  - The Container App secret `sql-conn` (`Server=tcp:sql-zgloszenia-mvp-qkxd.database.windows.net,1433;Database=sqldb-zgloszenia-mvp;Authentication=Active Directory Managed Identity;Encrypt=True;`) is exposed as `ConnectionStrings__Default`, but nothing reads it yet.
  - The database user `[ca-zgloszenia-api-mvp]` has only `db_datareader` and `db_datawriter`. The app deliberately has no DDL rights.
  - The SQL server is Entra-only with an `AllowAzureServices` firewall rule.
- **The CI identity has no database access yet.** `gh-zgloszenia-deploy-mvp` (OIDC, Contributor on `rg-zgloszenia-mvp`) can manage firewall rules but has no database user. That is why the F-01 unknown and Q-6 (#34) are open.
- **The deploy pipeline** (`.github/workflows/deploy.yml`) runs `test` → `image` → `deploy-api` (smoke test on `/health`, then an automatic image rollback if it fails) → `deploy-client`. The OIDC subject requires `environment: production`.
- **Prior design:** `context/changes/deployment/deployment-plan.md` "Phase 7" already sketches this work: `EnableRetryOnFailure`, `AddDbContextCheck`, docker compose SQL auth locally, and a CI migrations job with `migrations bundle`, a temporary runner firewall rule and `Active Directory Default`. This plan implements that sketch.

## Desired End State

- A developer runs `docker compose up -d`, sets one user-secret and runs `dotnet ef database update`. The local database then has `__EFMigrationsHistory` with `InitialCreate`. The API starts against it and `/health` returns `Healthy`.
- The API refuses to start when `ConnectionStrings:Default` is missing or empty. `/health` returns 503 `Unhealthy` when the database is unreachable.
- `dotnet test` runs every integration test against a throwaway SQL Server container (Testcontainers) with migrations applied. This works locally and on GitHub-hosted runners.
- A PR fails CI when the EF model has changes that no migration covers.
- A merge to `main` runs a `migrate` job that applies pending migrations to Azure SQL as `gh-zgloszenia-deploy-mvp` before `deploy-api`. The temporary firewall rule is always removed.
- Production `/health` returns `Healthy` only while Azure SQL is reachable through the managed identity, and `__EFMigrationsHistory` in `sqldb-zgloszenia-mvp` contains `InitialCreate`.

### Key Discoveries:

- `Microsoft.EntityFrameworkCore.SqlServer` 10.0.15 depends on `Microsoft.Data.SqlClient` 6.1.7, which bundles `Azure.Identity`. So `Authentication=Active Directory Managed Identity` (API) and `Active Directory Default` (CI after `azure/login`) need no extra package. Stay on 10.0.15, the version the other ASP.NET packages already use. 11.0.0 exists but is a different major version.
- The options pattern to follow is `Program.cs:19-22` (`BindConfiguration` + `ValidateDataAnnotations` + `ValidateOnStart`).
- When a test runs in the Development environment, the host loads the API's user-secrets. Once a local connection string is stored there, tests would silently use the docker compose database unless the test factory overrides `ConnectionStrings:Default`.
- The temporary-firewall-rule plus `if: always()` cleanup design and the role set `db_ddladmin` + `db_datareader` + `db_datawriter` for the CI user come from `context/changes/deployment/deployment-plan.md:325-333`.

## What We're NOT Doing

- No business tables, entities or `DbSet`s. The only migration is an empty `InitialCreate`.
- No ASP.NET Core Data Protection key persistence. It moves to S-01, together with Identity, its only consumer.
- No Application-layer interface over `AppDbContext`. Nothing consumes data yet. S-01/S-02 add interfaces when they need them.
- No migrations at API startup, in any environment. Locally they are applied with `dotnet ef database update`, and in production by the `migrate` job.
- No DDL rights for the app identity `[ca-zgloszenia-api-mvp]`.
- No change to Container Apps replicas, ingress or SKU. The only probe change is the startup probe's `timeoutSeconds` (3 → 10 s), applied in Phase 3 with the user's approval (see Critical Implementation Details).
- No automated weekly cleanup of leftover `gh-*` firewall rules. The runbook documents the manual cleanup.
- No APM or extra observability beyond the database health check.

## Implementation Approach

Build from the inside out, so every phase ends in a state that can be checked:

1. Local first: EF Core, compose, migration tooling.
2. Then the runtime guarantees and the test harness that proves them.
3. Then the production path: CI database user, `migrate` job, docs.

The API is the startup project for `dotnet ef`. The `DbContext` configuration reads the connection string straight from `IConfiguration`, without validation, so design-time tools (`migrations add`, `migrations bundle`, `has-pending-model-changes`) work without one. `ValidateOnStart` guards the running app, and the tools never start the host. The `migrate` job runs in parallel with `image`, and `deploy-api` waits for both. Migrations are additive, so the currently running revision keeps working on the new schema, and an image rollback doesn't need a schema rollback.

## Critical Implementation Details

**Ordering:** the CI database user (Phase 3, change 1) must exist before the first merge that contains the `migrate` job. Otherwise `migrate` fails with "Login failed for token-identified principal", and `deploy-api` (which needs `migrate`) is skipped. Nothing breaks, but nothing deploys either. The agent runs the grant only after the user explicitly approves it during implementation, and removes its own temporary `dev-*` firewall rule afterwards.

**Generated code vs `dotnet format`:** EF-generated migration and snapshot files may not satisfy `.editorconfig` (not every generated file carries an `<auto-generated>` header), and CI runs `dotnet format --verify-no-changes`. Decision: `.editorconfig` gets a `[**/Persistence/Migrations/*.cs]` section with `generated_code = true`. `dotnet format` skips generated code by default, so no manual step follows `migrations add` in later slices. Mention it in the README next to the migration command.

**Health check time budget:** `CanConnectAsync` (used by `AddDbContextCheck`) retries login failures (18456) and timeouts (-2) for up to 1 minute inside `SqlServerDatabaseCreator`, and `EnableRetryOnFailure` adds retries for transient errors. The health check registration has no timeout by default. So the check gets an explicit limit, and every outer timeout sits above it:
- database check timeout **8 s** (Phase 2, change 2);
- startup probe `timeoutSeconds` **10 s** (Phase 3, change 4). The first Entra token plus the cross-region connection can take 5–10 s (deployment-plan.md Phase 7), so the current 3 s is raised before the first deploy, not after a failed one. The readiness probe keeps 3 s: it runs after the startup probe has warmed the token and the connection pool;
- deploy smoke-test `curl --max-time` **15 s** (Phase 3, change 2).

The client's `ApiHealthService` gives up after 5 s and then shows the API as unavailable, which is acceptable.

## Phase 1: EF Core and local SQL Server

### Overview

Add EF Core to Infrastructure, register `AppDbContext` in the API, provide a local SQL Server through docker compose, pin `dotnet-ef`, generate the empty `InitialCreate` migration, and document the local setup. The `/health` check and startup validation are not added yet, so the existing tests keep passing without a database.

### Changes Required:

#### 1. Local tool manifest

**File**: `.config/dotnet-tools.json`

**Intent**: Pin `dotnet-ef` so every machine and CI use the same EF tooling.

**Contract**: Local tool `dotnet-ef` version `10.0.15`. Used via `dotnet tool restore` + `dotnet ef …`.

#### 2. Infrastructure project

**File**: `src/ZgloszeniaWspolnoty.Infrastructure/ZgloszeniaWspolnoty.Infrastructure.csproj`, delete `src/ZgloszeniaWspolnoty.Infrastructure/Class1.cs`

**Intent**: Give Infrastructure the SQL Server provider and the ASP.NET shared framework (options binding and validation now, Identity in S-01), and remove the template placeholder.

**Contract**: `PackageReference Microsoft.EntityFrameworkCore.SqlServer 10.0.15`, `FrameworkReference Microsoft.AspNetCore.App`.

#### 3. DbContext

**File**: `src/ZgloszeniaWspolnoty.Infrastructure/Persistence/AppDbContext.cs`

**Intent**: The single unit of work for the app. Empty for now, so the first migration creates only the history table.

**Contract**: `public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)`, with no `DbSet`s. Migrations live in `Persistence/Migrations` inside the Infrastructure assembly.

#### 4. Infrastructure registration

**File**: `src/ZgloszeniaWspolnoty.Infrastructure/DependencyInjection.cs`

**Intent**: One composition entry point that Infrastructure owns, so `Program.cs` stays thin and later slices register their services here.

**Contract**: `public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)`.
- Registers `AddDbContext<AppDbContext>`, using `UseSqlServer(configuration.GetConnectionString("Default"), sql => sql.EnableRetryOnFailure())`.
- The connection string is read without validation, so the design-time tools work without one.

#### 5. API wiring and design-time support

**File**: `src/ZgloszeniaWspolnoty.Api/Program.cs`, `src/ZgloszeniaWspolnoty.Api/ZgloszeniaWspolnoty.Api.csproj`

**Intent**: Call `AddInfrastructure`, make the API the EF startup project, and enable user-secrets for the local connection string.

**Contract**:
- `builder.Services.AddInfrastructure(builder.Configuration);`
- csproj: `PackageReference Microsoft.EntityFrameworkCore.Design 10.0.15` with `PrivateAssets=all`, plus a `UserSecretsId` (via `dotnet user-secrets init`).
- Configuration key: `ConnectionStrings:Default`. Production already supplies it as `ConnectionStrings__Default`.

#### 6. Local SQL Server

**File**: `docker-compose.yml` (repo root), `.env.example`

**Intent**: The same SQL Server 2022 container on macOS (Apple Silicon, via Rosetta) and Windows. The password is never committed.

**Contract**:
- Service `sqlserver`, image `mcr.microsoft.com/mssql/server:2022-latest`, `platform: linux/amd64`, `ACCEPT_EULA=Y`.
- `MSSQL_SA_PASSWORD` comes from a gitignored `.env`, and compose fails with a clear message if it is unset (`${MSSQL_SA_PASSWORD:?…}`).
- Port `1433:1433`, a named volume, and a healthcheck using `/opt/mssql-tools18/bin/sqlcmd -C`.
- `.env.example` holds a placeholder and notes the SQL Server password policy.

#### 7. Initial migration

**File**: `src/ZgloszeniaWspolnoty.Infrastructure/Persistence/Migrations/*_InitialCreate.cs`, `AppDbContextModelSnapshot.cs`, `.editorconfig`

**Intent**: An empty migration that proves the full migration path.

**Contract**: Generated with `dotnet ef migrations add InitialCreate --project src/ZgloszeniaWspolnoty.Infrastructure --startup-project src/ZgloszeniaWspolnoty.Api --output-dir Persistence/Migrations`. `Up`/`Down` are empty. `.editorconfig` gets the `[**/Persistence/Migrations/*.cs]` section with `generated_code = true` (see Critical Implementation Details).

#### 8. README

**File**: `README.md` (Polish)

**Intent**: Local setup, step by step, for both machines.

**Contract**:
- In "Wymagania", Docker Desktop becomes required.
- A new subsection "Baza danych (lokalnie)" under "Uruchomienie":
  1. `cp .env.example .env` and set a password
  2. `docker compose up -d`
  3. `dotnet user-secrets set ConnectionStrings:Default "Server=localhost,1433;Database=ZgloszeniaWspolnoty;User Id=sa;Password=…;TrustServerCertificate=True" --project src/ZgloszeniaWspolnoty.Api`
  4. `dotnet tool restore`
  5. `dotnet ef database update --project src/ZgloszeniaWspolnoty.Infrastructure --startup-project src/ZgloszeniaWspolnoty.Api`
- The commands for adding a migration.
- The "Konfiguracja" table gets a row for `ConnectionStrings:Default`.

### Success Criteria:

#### Automated Verification:

- Solution builds: `dotnet build ZgloszeniaWspolnoty.slnx`
- Existing tests still pass: `dotnet test ZgloszeniaWspolnoty.slnx`
- Style check passes: `dotnet format ZgloszeniaWspolnoty.slnx --verify-no-changes`
- EF tooling restores and sees no pending model changes: `dotnet tool restore && dotnet ef migrations has-pending-model-changes --project src/ZgloszeniaWspolnoty.Infrastructure --startup-project src/ZgloszeniaWspolnoty.Api`
- The local container becomes healthy: `docker compose up -d --wait`

#### Manual Verification:

- After following the README, `dotnet ef database update` succeeds and `__EFMigrationsHistory` in the local `ZgloszeniaWspolnoty` database contains `InitialCreate`
- The API starts locally with the user-secret connection string and `/health` still returns `Healthy`

**Implementation Note**: After completing this phase and all automated verification passes, pause here for manual confirmation from the human that the manual testing was successful before proceeding to the next phase.

---

## Phase 2: Database health check and Testcontainers tests

### Overview

Make the database part of the API's runtime guarantees: the API fails fast without a connection string, and `/health` checks the database. Move every integration test onto a shared SQL Server container with migrations applied. Make CI reject model changes that no migration covers.

### Changes Required:

#### 1. Connection string validation

**File**: `src/ZgloszeniaWspolnoty.Infrastructure/Persistence/DatabaseOptions.cs`, `src/ZgloszeniaWspolnoty.Infrastructure/DependencyInjection.cs`

**Intent**: Stop the API at startup with a clear error when `ConnectionStrings:Default` is missing or empty, following the `WeatherForecastOptions` pattern.

**Contract**:
- `DatabaseOptions` has `SectionName = "ConnectionStrings"` and `[Required] public string Default { get; init; }`.
- `AddInfrastructure` binds it with `BindConfiguration` + `ValidateDataAnnotations` + `ValidateOnStart`.
- The `DbContext` registration keeps reading raw configuration, so the design-time tools are unaffected.

#### 2. Database health check

**File**: `src/ZgloszeniaWspolnoty.Api/Program.cs`, `src/ZgloszeniaWspolnoty.Api/ZgloszeniaWspolnoty.Api.csproj`

**Intent**: `/health` reports `Unhealthy` (503) when the database can't be reached. Readiness and the deploy smoke test then cover the database too.

**Contract**:
- `PackageReference Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore 10.0.15`.
- `AddHealthChecks().AddDbContextCheck<AppDbContext>("database")`.
- The `database` registration gets `Timeout = TimeSpan.FromSeconds(8)`. `AddDbContextCheck` has no timeout parameter, so set it after the registration with `builder.Services.Configure<HealthCheckServiceOptions>(o => o.Registrations.Single(r => r.Name == "database").Timeout = …)`. Without it, a login failure keeps `/health` busy for ~60 s (see Critical Implementation Details).
- The response body stays the plain `Healthy`/`Unhealthy` string, which the client and probes depend on. Update the comment at `Program.cs:13-14`.

#### 3. Shared test factory with SQL Server container

**File**: `tests/ZgloszeniaWspolnoty.Api.IntegrationTests/ApiFactory.cs`, `tests/ZgloszeniaWspolnoty.Api.IntegrationTests/ApiCollection.cs`, `tests/ZgloszeniaWspolnoty.Api.IntegrationTests/ZgloszeniaWspolnoty.Api.IntegrationTests.csproj`

**Intent**: One SQL Server container per test run, migrated once and shared by all integration tests. Tests never touch the developer's compose database.

**Contract**:
- `PackageReference Testcontainers.MsSql 4.17.0`.
- `ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime`:
  - starts an `MsSqlContainer` on image `mcr.microsoft.com/mssql/server:2022-latest`;
  - sets `InitialCatalog = "ZgloszeniaWspolnoty"` on the container's connection string (`SqlConnectionStringBuilder`). Testcontainers defaults to `master`, and the schema must not land in the system database;
  - applies migrations once with `Database.MigrateAsync()` on an `AppDbContext` built from that connection string, which also creates the database;
  - overrides `ConnectionStrings:Default` with `UseSetting` in `ConfigureWebHost`;
  - implements `Task IAsyncLifetime.DisposeAsync()` explicitly, because `WebApplicationFactory` already declares `ValueTask DisposeAsync()` (CS0738). It disposes the container, then calls `base.DisposeAsync()`.
- `[CollectionDefinition("Api")] ApiCollection : ICollectionFixture<ApiFactory>`.

#### 4. Existing integration tests

**File**: `tests/ZgloszeniaWspolnoty.Api.IntegrationTests/{HealthEndpointTests,ForwardedHeadersTests,WeatherForecastEndpointTests,WeatherHubTests}.cs`

**Intent**: Run the existing tests against the shared factory, with no change to what they assert.

**Contract**: Replace `IClassFixture<WebApplicationFactory<Program>>` with `[Collection("Api")]` and an `ApiFactory` constructor parameter. `WithWebHostBuilder` customisations keep working on the derived factory.

#### 5. New health and startup tests

**File**: `tests/ZgloszeniaWspolnoty.Api.IntegrationTests/HealthEndpointTests.cs`, `tests/ZgloszeniaWspolnoty.Api.IntegrationTests/DatabaseConfigurationTests.cs`

**Intent**: Prove that the database check and the startup guard are wired.

**Contract**:
- `Health_WhenApiIsRunning_ReturnsHealthy` stays as it is, and now means the database is reachable.
- `Health_WhenDatabaseIsUnreachable_ReturnsServiceUnavailable`:
  - `WithWebHostBuilder` + `UseSetting("ConnectionStrings:Default", "Server=127.0.0.1,1;Database=x;User Id=sa;Password=x;Connect Timeout=1;TrustServerCertificate=True")`;
  - expects 503 and `Unhealthy`, and must finish in under ~15 s.
  - "Connection refused" (10061) is not retried by EF, so this test does not exercise the check timeout.
- `Health_WhenDatabaseLoginFails_ReturnsServiceUnavailableWithinTimeout`:
  - the container's connection string with a wrong password (error 18456, which EF retries for up to 1 minute);
  - expects 503 and `Unhealthy` in under ~12 s, which proves the 8 s check timeout.
- `Startup_WithoutConnectionString_Fails`: `UseSetting("ConnectionStrings:Default", "")`, then expects `CreateClient()` to throw `OptionsValidationException`.

#### 6. CI model check

**File**: `.github/workflows/ci.yml`

**Intent**: A PR that changes the EF model without a migration fails before merge. This also checks the design-time path without a connection string.

**Contract**: After Build in `build-test`, add the steps `dotnet tool restore` and `dotnet ef migrations has-pending-model-changes --project src/ZgloszeniaWspolnoty.Infrastructure --startup-project src/ZgloszeniaWspolnoty.Api --no-build --configuration Release`.

### Success Criteria:

#### Automated Verification:

- All tests pass against the Testcontainers database: `dotnet test ZgloszeniaWspolnoty.slnx`
- Health tests pass, including the unreachable-database and login-failure cases: `dotnet test tests/ZgloszeniaWspolnoty.Api.IntegrationTests --filter "FullyQualifiedName~HealthEndpointTests"`
- Startup guard test passes: `dotnet test tests/ZgloszeniaWspolnoty.Api.IntegrationTests --filter "FullyQualifiedName~DatabaseConfigurationTests"`
- Style check passes: `dotnet format ZgloszeniaWspolnoty.slnx --verify-no-changes`
- PR CI (`ci.yml`) is green on GitHub, including the pending-model-changes step and Testcontainers on the ubuntu runner

#### Manual Verification:

- With the compose container stopped, the locally running API answers `/health` with 503 `Unhealthy`. After `docker compose start` it returns `Healthy` again
- Starting the API with the user-secret removed fails at startup with a message that names `ConnectionStrings:Default`/`Default`

**Implementation Note**: After completing this phase and all automated verification passes, pause here for manual confirmation from the human that the manual testing was successful before proceeding to the next phase.

---

## Phase 3: Migrations in the production pipeline

### Overview

Give the CI identity DDL rights in Azure SQL and raise the startup probe timeout (both only after the user explicitly approves them during implementation, in one approval request), add the `migrate` job to `deploy.yml`, update the operational docs, and verify in production after the merge.

### Changes Required:

#### 1. CI database user (Azure, requires approval)

**File**: `infra/azure/sql/ci-migrations-user.sql` (new, committed, no secrets), command sequence documented in `context/deployment/runbook.md`

**Intent**: Let `gh-zgloszenia-deploy-mvp` apply migrations: create tables and write `__EFMigrationsHistory`. The app identity stays read/write only.

**Contract**: An idempotent T-SQL script:
- `IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'gh-zgloszenia-deploy-mvp') CREATE USER [gh-zgloszenia-deploy-mvp] FROM EXTERNAL PROVIDER;`
- `ALTER ROLE` adds the user to `db_ddladmin`, `db_datareader` and `db_datawriter`.

Execution, by the agent after the user's explicit approval:
1. `source infra/azure/env.sh`.
2. Add a temporary firewall rule `dev-<YYYYMMDD>` for the current IP.
3. `sqlcmd -S $SQL.database.windows.net -d $DB --authentication-method ActiveDirectoryDefault -i infra/azure/sql/ci-migrations-user.sql`.
4. Verify the memberships with a `sys.database_role_members` query.
5. Delete the temporary rule.

If `CREATE USER` returns "Principal could not be resolved", use the `WITH OBJECT_ID = '<sp object id>'` fallback (deployment-plan.md:251). The service principal object id is `ed943472-1384-466a-aeb5-cb0395ca2446`.

#### 2. `migrate` job

**File**: `.github/workflows/deploy.yml`

**Intent**: Apply pending migrations to Azure SQL as the CI identity before the new image goes live, without leaving the database open to the runner.

**Contract**:
- Workflow `env` gains `SQL: sql-zgloszenia-mvp-qkxd` and `DB: sqldb-zgloszenia-mvp`.
- New job `migrate`:
  - `needs: test`, `environment: production`, `permissions: id-token: write, contents: read`.
  - Steps:
    1. checkout
    2. setup-dotnet (`global.json`)
    3. `dotnet tool restore`
    4. `dotnet ef migrations bundle --project src/ZgloszeniaWspolnoty.Infrastructure --startup-project src/ZgloszeniaWspolnoty.Api --self-contained -r linux-x64 -o efbundle --force`
    5. `azure/login@v2` (same OIDC secrets)
    6. add firewall rule `gh-${{ github.run_id }}-${{ github.run_attempt }}` for the runner IP (`curl -sf https://api.ipify.org`)
    7. `./efbundle --connection "Server=tcp:$SQL.database.windows.net,1433;Database=$DB;Authentication=Active Directory Default;Encrypt=True;"`
    8. delete the rule with `if: always()`, tolerating a rule that was never created

  _Deviation (a2b773d, PR #37): `deploy.yml` also runs `dotnet restore src/ZgloszeniaWspolnoty.Api` between steps 3 and 4. `migrations bundle` builds without restoring, so the first Deploy after the merge (run 47600882666) failed on a fresh runner with NETSDK1004. Criterion 3.2 ran the bundle on an already restored checkout and couldn't catch it. Found in the implementation review (`reviews/impl-review.md`, F3)._
- `deploy-api` changes to `needs: [image, migrate]`.
- `deploy-api` smoke test: add `--max-time 15` to the `/health` curl, so a slow check can't stretch the 12 retries (the runbook already says "Always use `--max-time`").
- `image` and `migrate` run in parallel after `test`.

#### 3. Operational docs

**File**: `context/deployment/runbook.md`, `context/deployment/deploy-plan.md`, `context/changes/deployment/deployment-plan.md`, `CLAUDE.md`, `README.md`

**Intent**: Operators and future agents know that migrations run in CI, how to diagnose them, and that the database is now live.

**Contract**:
- **runbook:**
  - a "Migrations" section: the job's order, its identity, that a rollback doesn't undo a migration, how to list and remove leftover `gh-*` firewall rules, and the "Login failed for token-identified principal" diagnosis;
  - the CI user script and its approval requirement.
- **deploy-plan:**
  - the `sql-conn` row is no longer "Not used by the code yet";
  - a new row for the database user `gh-zgloszenia-deploy-mvp`;
  - Phase 7 is no longer listed as paused.
- **deployment-plan.md Phase 7:** tick the items this change delivered, and note that Data Protection moves to S-01.
- **CLAUDE.md:** EF Core + Azure SQL move from "Planned" to "Deployed", and the migration commands go under "Commands". CLAUDE.md currently has unrelated uncommitted edits from the user, so commit only this change's hunks, or ask the user first.
- **README "Wdrożenie":** one sentence about the `migrate` job.

#### 4. Startup probe timeout (Azure, requires approval)

**File**: `infra/azure/containerapp.probes.yaml`, the live Container App, and the probe line in `context/deployment/deploy-plan.md` and `runbook.md`

**Intent**: Give the first Entra token plus the cross-region connection (estimated at 5–10 s) room before the first deploy that checks the database, instead of reacting after a rollback.

**Contract**:
- Startup probe: `timeoutSeconds: 10`. `initialDelaySeconds 1`, `periodSeconds 3` and `failureThreshold 10` stay, so a healthy start is not slower. If Container Apps rejects a timeout longer than the period, use `periodSeconds: 10`.
- Readiness probe unchanged (3 s).
- Applied by the agent before the merge, after the user's explicit approval, asked together with change 1. Same method as deployment-plan Phase 4: export with `az containerapp show -o yaml`, replace the probes block, `az containerapp update --yaml`. Then check with `az containerapp show -n $APP -g $RG --query "properties.template.containers[0].probes"`.

### Success Criteria:

#### Automated Verification:

- CI database user exists with `db_ddladmin`, `db_datareader` and `db_datawriter` (verification query output), and the temporary `dev-*` rule is deleted (`az sql server firewall-rule list`). Needs the user's approval first (change 1), so an unattended run stops here
- Bundle builds locally exactly as the job builds it: `dotnet ef migrations bundle --project src/ZgloszeniaWspolnoty.Infrastructure --startup-project src/ZgloszeniaWspolnoty.Api --self-contained -r linux-x64 -o efbundle --force`
- Workflow YAML is valid and the job graph is test → (image ∥ migrate) → deploy-api → deploy-client: `ruby -ryaml -e 'YAML.load_file(".github/workflows/deploy.yml")["jobs"].each { |k, v| puts "#{k}: #{Array(v["needs"]).join(",")}" }'` prints `test:`, `image: test`, `migrate: test`, `deploy-api: image,migrate`, `deploy-client: deploy-api`
- PR CI is green
- Startup probe in Azure has `timeoutSeconds` 10: `az containerapp show -n $APP -g $RG --query "properties.template.containers[0].probes"`. Needs the user's approval first (change 4)

#### Manual Verification:

- After the user merges the PR, the Deploy run shows `migrate` green (bundle applied, firewall rule removed) and `deploy-api` green with a Healthy revision
- Production `/health` returns `Healthy`, and the deployed client's API status shows the API as available
- `SELECT MigrationId FROM __EFMigrationsHistory` in `sqldb-zgloszenia-mvp` returns `InitialCreate`
- `az sql server firewall-rule list` shows no leftover `gh-*` or `dev-*` rules

**Implementation Note**: After completing this phase and all automated verification passes, pause here for manual confirmation from the human that the manual testing was successful before proceeding to the next phase.

---

## Testing Strategy

### Unit Tests:

- None in this change. There are no domain rules yet. `ZgloszeniaWspolnoty.Domain.Tests` stays as it is.

### Integration Tests:

- Every existing API test runs against a migrated Testcontainers SQL Server through `ApiFactory`.
- `/health` is `Healthy` with the database, and 503 `Unhealthy` with an unreachable one or a failed login (the latter within the 8 s check timeout).
- Startup fails with `OptionsValidationException` when `ConnectionStrings:Default` is empty.
- The migrations themselves are exercised by the fixture's `MigrateAsync`. Model drift is caught by `has-pending-model-changes` in CI.

### Manual Testing Steps:

1. Fresh clone on macOS (and later Windows): follow the README database section, then run `dotnet ef database update`. `/health` returns `Healthy`.
2. `docker compose stop`: `/health` returns 503. `docker compose start`: `Healthy`.
3. After the merge, watch the Deploy run: `migrate`, then `deploy-api`. Check production `/health`, `__EFMigrationsHistory` and the firewall rule list.

## Performance Considerations

- `EnableRetryOnFailure` absorbs transient Basic DTU throttling. The readiness probe hits the database every 10 s, which is negligible for Basic and doesn't conflict with scale-to-zero (probes don't run on a zero-replica app).
- The API (polandcentral) and SQL (swedencentral) are in different regions, which adds ~20–30 ms per round trip. That is accepted in `infrastructure.md` and doesn't matter for a single connectivity check.
- Testcontainers adds ~10–20 s per test run, because the container starts once per run (collection fixture). Under Rosetta on Apple Silicon it is slower.

## Migration Notes

- `InitialCreate` is empty and only creates `__EFMigrationsHistory`, so it is safe to apply to the existing empty production database.
- Keep all future migrations additive (CLAUDE.md, runbook). The image rollback in `deploy-api` doesn't undo a migration.
- **Probe timing:** the startup probe timeout is raised to 10 s before the first deploy (Phase 3, change 4). This is the probe tolerance increase anticipated in deployment-plan.md:322. If startup probes still fail while the database is reachable, look in the app logs for timed-out `database` checks. Raising `failureThreshold` is the next step, and it again needs the user's approval.

## References

- Roadmap item: `context/foundation/roadmap.md` F-01 (`sql-walking-skeleton`), GitHub issue #17, related question Q-6 (#34)
- Prior design: `context/changes/deployment/deployment-plan.md` "Phase 7: EF Core + Azure SQL wiring" (lines 319-333)
- Azure state: `context/deployment/deploy-plan.md:11-39`, `infra/azure/env.sh`, `infra/azure/containerapp.probes.yaml`
- Options pattern: `src/ZgloszeniaWspolnoty.Api/Program.cs:19-22`
- Health endpoint: `src/ZgloszeniaWspolnoty.Api/Program.cs:13-15,75-76`
- Test pattern: `tests/ZgloszeniaWspolnoty.Api.IntegrationTests/HealthEndpointTests.cs`, `WeatherHubTests.cs`
- Stack decisions: `context/foundation/tech-stack.md` (database, local_dev, cross_platform_dev)

## Progress

> Convention: `- [ ]` pending, `- [x]` done. Append ` — <commit sha>` when a step lands. Do not rename step titles. See `references/progress-format.md`.

### Phase 1: EF Core and local SQL Server

#### Automated

- [x] 1.1 Solution builds — 2048d86
- [x] 1.2 Existing tests still pass — 2048d86
- [x] 1.3 Style check passes — 2048d86
- [x] 1.4 EF tooling restores and sees no pending model changes — 2048d86
- [x] 1.5 The local container becomes healthy — 2048d86

#### Manual

- [x] 1.6 dotnet ef database update creates __EFMigrationsHistory with InitialCreate locally — 2048d86
- [x] 1.7 API starts locally with the user-secret connection string and /health is Healthy — 2048d86

### Phase 2: Database health check and Testcontainers tests

#### Automated

- [x] 2.1 All tests pass against the Testcontainers database — 2339ca3
- [x] 2.2 Health tests pass, including the unreachable-database and login-failure cases — 2339ca3
- [x] 2.3 Startup guard test passes — 2339ca3
- [x] 2.4 Style check passes — 2339ca3
- [x] 2.5 PR CI is green, including the pending-model-changes step and Testcontainers — 2339ca3

#### Manual

- [x] 2.6 /health is 503 with the compose container stopped and Healthy after it starts — 2339ca3
- [x] 2.7 API without the connection string fails at startup with a clear message — 2339ca3

### Phase 3: Migrations in the production pipeline

#### Automated

- [x] 3.1 CI database user exists with the three roles and the temporary dev rule is deleted — 129a0dd
- [x] 3.2 Bundle builds locally exactly as the job builds it — 129a0dd
- [x] 3.3 Workflow job graph is test, image and migrate in parallel, deploy-api, deploy-client — 129a0dd
- [x] 3.4 PR CI is green — 129a0dd
- [x] 3.9 Startup probe in Azure has timeoutSeconds 10 — 129a0dd

#### Manual

- [x] 3.5 Deploy run after merge shows migrate and deploy-api green
- [x] 3.6 Production /health is Healthy and the client shows the API as available
- [x] 3.7 __EFMigrationsHistory in production contains InitialCreate
- [x] 3.8 No leftover gh-* or dev-* firewall rules
