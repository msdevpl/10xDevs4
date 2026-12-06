# Sign in to seeded accounts (S-01) — Implementation Plan

## Overview

Residents, administration staff and the manager sign in with e-mail and password (also on a phone) to accounts prepared at deployment, and each sees their role's screen in a new MudBlazor layout that replaces the Bootstrap template. The backend is ASP.NET Core Identity + a self-issued JWT (~15 min, role claim) + a rotating refresh token stored in the database, as decided in `context/foundation/tech-stack.md`. The whole Weather demo (API, SignalR hub, contracts, page, tests) is removed along the way. Everything about accounts forms one **accounts module** inside the existing API (decision 2026-12-06: a module, not a separate API), with its tables in their own SQL schema `identity`. S-01 builds the module's sign-in half; S-10 adds account management to the same module. Roadmap: S-01, GitHub issue #18. PRD: FR-002, NFR (phone, access only for authorized roles), Access Control.

## Current State Analysis

- **No authentication.** `src/ZgloszeniaWspolnoty.Api/Program.cs:84` has a bare `app.UseAuthorization()` with no scheme, and no endpoint is protected.
- **Empty database.** `AppDbContext` (`src/ZgloszeniaWspolnoty.Infrastructure/Persistence/AppDbContext.cs:8`) has no entities, and the `InitialCreate` migration is empty. Application and Domain are empty `Class1.cs` placeholders.
- **The client is the template.** Bootstrap in `wwwroot/index.html:9`, Home/Counter/Weather pages, a Bootstrap `NavMenu`, no MudBlazor package. There is a single scoped `HttpClient` without an `Authorization` header (`Client/Program.cs:20`).
- **The Weather demo is spread across:** `Api/Weather/*`, `Api/Controllers/WeatherForecastController.cs`, `AddSignalR`/`MapHub` in `Program.cs:30-41,86`, `Contracts/IWeatherClient.cs`, `Contracts/WeatherForecast.cs`, `Client/Pages/Weather.razor`, the `Microsoft.AspNetCore.SignalR.Client` package in the client and tests, `WeatherForecastEndpointTests`, `WeatherHubTests`, the `WeatherForecast` section in `appsettings.json`, `ZgloszeniaWspolnoty.Api.http`, CLAUDE.md and README.
- **Tests** run on a real SQL Server via Testcontainers: one container per run, migrated once (`tests/.../ApiFactory.cs:16-41`). The `Api` collection runs tests sequentially on one shared database.
- **Production:** the API identity has only `db_datareader` + `db_datawriter` in Azure SQL (runbook). The API can write accounts, but DDL runs only in the `migrate` job of `deploy.yml`. Any change to Container Apps secrets needs the user's approval (runbook: "Infra shape… secret rotation").

## Desired End State

- An anonymous user opening the client lands on `/logowanie`. After signing in with e-mail and password, a resident lands on `/zgloszenia`, the manager on `/kolejka`, and staff on `/administracja`. Each screen greets the user by name, using data from the protected `GET /api/me`.
- Opening another role's screen shows "Brak dostępu". Opening a protected URL while signed out redirects to `/logowanie` and returns to that URL after sign-in.
- The session lasts until the tab is closed (sessionStorage). F5 does not end it. The access token refreshes silently. "Wyloguj" revokes the refresh token on the server.
- Passwords follow the default Identity policy. After 5 failed attempts the account locks for 5 minutes.
- Seeded accounts are created at API startup by a seeder reading the `SeedAccounts` section: from user-secrets locally, from Container Apps secrets in production. The seeder never overwrites existing accounts or passwords.
- Every API endpoint except `/health`, login, refresh and logout requires an authenticated user (fallback policy).
- No trace of the Weather demo or Bootstrap remains. The client uses only MudBlazor 9.14.0.
- All of this works in production after the merge to `main`, verified on a phone.

### Key Discoveries:

- `ApiFactory` overrides config with `UseSetting`, and `DatabaseConfigurationTests.cs:14` shows the "startup without required config throws `OptionsValidationException`" test pattern. The JWT key reuses it.
- `HealthEndpointTests` build hosts with an unreachable database and time `/health` (< 12–15 s). The seeder therefore must not block host startup, and must not touch the database when its list is empty.
- `ForwardedHeadersTests` and `HealthEndpointTests` only use `/health`, so removing Weather doesn't affect them. `/health` needs `AllowAnonymous()` once the fallback policy is on.
- CORS already has `AllowAnyHeader()`, so the `Authorization` header passes unchanged (`Program.cs:49-55`). `AllowCredentials()` stays for the planned SignalR (tech-stack), even though tokens don't use cookies.
- `staticwebapp.config.json` has a `navigationFallback`, so the new client routes (`/logowanie`, `/zgloszenia`, …) work as deep links without changes.
- NuGet versions (checked 2026-12-06): MudBlazor 9.14.0; `Microsoft.AspNetCore.Authentication.JwtBearer`, `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `Microsoft.AspNetCore.Components.Authorization` 10.0.15, aligned with the other packages.

## What We're NOT Doing

- **Google sign-in.** Deferred to its own slice after the main path (decided during planning). S-01 only keeps the door open: accounts are identified by e-mail, and token issuing lives in one service (`ITokenService`) that a future `/api/auth/google` will reuse. The new slice must be added to the roadmap via `/10x-roadmap`.
- Creating accounts in the app (FR-001): S-10. No self-registration.
- Password change or reset. S-10 (`account-creation`) owns reset by staff (temporary password) and the password change in "My account"; S-13 (`account-email-links`) owns the single-use e-mail links (reset valid 10 minutes, invitation 72 hours). Without them, S-01 has no need to persist Data Protection keys or register token providers (`AddDefaultTokenProviders`); S-10 and S-13 add them when they need them.
- "Remember me" and sessions longer than the tab's lifetime.
- A community model (`CommunityId` on the account). The MVP has one community, and the column can be added additively in S-02.
- Real features on the role screens. They stay empty states for S-02, S-05 and S-10 to fill.
- SignalR hub authorization. No hub remains after Weather is removed.
- Infrastructure shape (replicas, ingress, SKU) or RBAC changes. The only Azure changes are Container App secrets and environment variables, with approval.

## Implementation Approach

Clean up first (Phase 1), so the fallback authorization policy and the new layout don't have to account for the demo. Then the data layer (Phase 2), the API (Phase 3), the client (Phase 4) and production (Phase 5). Each phase ends with a green build, green tests and its own commit.

Layering follows CLAUDE.md:
- **Contracts:** DTOs, roles and auth routes shared by API and client.
- **Application:** the `IAuthService` interface and its result type.
- **Infrastructure:** Identity, EF Core, the service implementations and the seeder.
- **Api:** a thin `AuthController`, JwtBearer and policy configuration.
- **Domain:** unchanged, since there are no domain rules here.

No MediatR and no generic repository.

**Accounts module (decision 2026-12-06).** Account management (sign-in now; list, creation with a temporary password, staff reset and "My account" in S-10; editing, blocking, deleting with anonymization, role changes and account history in S-12; e-mail invitation and reset links in S-13) is one module of the existing API, not a separate service. A separate API was rejected: it would need a second token issuer and key sharing (or RS256 + JWKS), copies or cross-service calls for reporter data (FR-013, FR-015), distributed deletes, a second Container App and pipeline job, all with no benefit for one community and one developer before 2027-01-10. The module consists of:
- `Contracts/Auth/*` (S-01) and `Contracts/Users/*` (S-10, S-12, S-13);
- `Application/Auth/*` (S-01) and `Application/Users/*` (S-10, S-12, S-13);
- `Infrastructure/Identity/*` (`AppUser`, `RefreshToken`, seeder, services, and the account management of S-10, S-12 and S-13);
- `Api/Controllers/AuthController` (`/api/auth/*`, `/api/me`) and, from S-10 on, `UsersController` (`/api/users/*`);
- the SQL schema `identity` for all Identity tables and `RefreshTokens`.

Boundary rules for every later slice:
- Only `Infrastructure/Identity` touches `UserManager`, `SignInManager`, `AppUser`, `RefreshToken` and the `identity` tables. Other modules (tickets from S-02 on) store a user as a plain `Guid` (e.g. `ReporterId`) and never navigate to `AppUser`.
- Other modules that need user data (the reporter's name and contact for staff, FR-013/FR-015) get it through an Application interface owned by the accounts module (e.g. `IUserDirectory`, added by the first slice that needs it), never by joining Identity tables in their own queries.
- A foreign key from another module's table to `identity.AspNetUsers` is allowed for integrity, but with `ON DELETE NO ACTION` (no cascade across modules).
- There is still one `AppDbContext` and one migration history; the module boundary is a schema and a folder boundary, not a second database.

## Critical Implementation Details

- **`AddIdentityCore`, not `AddIdentity`.** `AddIdentity` registers cookie schemes and overrides the default scheme, which clashes with JwtBearer. Use `AddIdentityCore<AppUser>().AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<AppDbContext>().AddSignInManager()`. Sign-in goes through `SignInManager.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true)`, which needs no cookies.
- **JWT claim mapping.** Set `MapInboundClaims = false` and `NameClaimType = "name"`, `RoleClaimType = "role"` in `TokenValidationParameters`, otherwise `[Authorize(Roles = …)]` won't see the role. Set `ClockSkew` to 30 s: the default 5 minutes stretches a 15-minute token to 20.
- **Seeded roles need a fixed `ConcurrencyStamp`.** `IdentityRole` generates a random `ConcurrencyStamp`. With a fresh GUID in `HasData` on every build, the CI `has-pending-model-changes` check would always report changes. `Id`, `Name`, `NormalizedName` and `ConcurrencyStamp` must all be constants.
- **The seeder doesn't block startup.** The hosted service seeds in the background (`BackgroundService`) and catches and logs exceptions. With an empty `SeedAccounts` it never connects to the database. Otherwise the `/health` tests with an unreachable database would wait on EF retries (~60 s), and in production an unreachable database would cause a crash loop instead of a 503 from `/health`.
- **Production order: secrets before the merge.** `JwtOptions` uses `ValidateOnStart`. If the new image goes live without `Jwt__SigningKey`, the revision won't start, the smoke test fails, and `deploy.yml` rolls the image back. The (additive) migration stays in the database, which is safe, but the deploy is red. Set the secrets and environment variables on the running app before the merge; the old code ignores them.
- **Shared session state in the client must be a singleton.** `IHttpClientFactory` creates a `DelegatingHandler` in its own DI scope, so a scoped session service would be a different instance in the handler than in the `AuthenticationStateProvider`. WASM has one user anyway, and `IJSRuntime` is a singleton.
- **Identity tables live in schema `identity`.** Set the schema per entity with `ToTable(<name>, IdentitySchema.Name)` after `base.OnModelCreating`, for all seven Identity entities (`AppUser`, `IdentityRole<Guid>`, `IdentityUserRole<Guid>`, `IdentityUserClaim<Guid>`, `IdentityUserLogin<Guid>`, `IdentityRoleClaim<Guid>`, `IdentityUserToken<Guid>`) and for `RefreshToken`. Don't use `HasDefaultSchema`: it would also move every later ticket table and `__EFMigrationsHistory`. The schema must be in place before the migration first reaches production: moving tables between schemas later is not additive, because a rolled-back image would query `dbo.AspNetUsers`.
- **One refresh at a time.** Parallel requests that get a 401 must not each send the same refresh token. Reusing a rotated token counts as token reuse, which revokes the whole family and signs the user out. Serialize refreshing in the client (`SemaphoreSlim`), and let requests waiting on an in-flight refresh use its result.

## Phase 1: Remove the Weather demo

### Overview

Removes the Weather demo from the API, contracts, client, tests and documentation, together with the SignalR registration. The solution builds and the remaining tests pass.

### Changes Required:

#### 1. API

**File**: `src/ZgloszeniaWspolnoty.Api/Weather/` (whole folder), `src/ZgloszeniaWspolnoty.Api/Controllers/WeatherForecastController.cs`, `src/ZgloszeniaWspolnoty.Api/Program.cs`, `src/ZgloszeniaWspolnoty.Api/appsettings.json`, `src/ZgloszeniaWspolnoty.Api/appsettings.Development.json`, `src/ZgloszeniaWspolnoty.Api/ZgloszeniaWspolnoty.Api.http`

**Intent**: Remove the demo files and their registration: Weather options, store, `BackgroundService`, `AddSignalR`, `MapHub`, the `WeatherForecast` section and the `ZgloszeniaWspolnoty.Api.Weather` log level. Remove the `/weatherforecast` request from the `.http` file; the file stays for the Phase 3 auth requests.

**Contract**: `GET /weatherforecast` and `/hubs/weather` are gone. The CORS policy stays unchanged, including `AllowCredentials()`; its comment says it is kept for the planned SignalR (tech-stack).

#### 2. Contracts and client

**File**: `src/ZgloszeniaWspolnoty.Contracts/IWeatherClient.cs`, `src/ZgloszeniaWspolnoty.Contracts/WeatherForecast.cs`, `src/ZgloszeniaWspolnoty.Client/Pages/Weather.razor`, `src/ZgloszeniaWspolnoty.Client/Layout/NavMenu.razor`, `src/ZgloszeniaWspolnoty.Client/ZgloszeniaWspolnoty.Client.csproj`

**Intent**: Remove the Weather contracts, the page, its menu link and the `Microsoft.AspNetCore.SignalR.Client` package from the client. The rest of the template (Home, Counter, Bootstrap) stays until Phase 4.

**Contract**: The Contracts project is empty until Phase 2 and stays referenced by Api, Application and Client.

#### 3. Tests

**File**: `tests/ZgloszeniaWspolnoty.Api.IntegrationTests/WeatherForecastEndpointTests.cs`, `tests/ZgloszeniaWspolnoty.Api.IntegrationTests/WeatherHubTests.cs`, `tests/ZgloszeniaWspolnoty.Api.IntegrationTests/ZgloszeniaWspolnoty.Api.IntegrationTests.csproj`

**Intent**: Remove both test files and the `Microsoft.AspNetCore.SignalR.Client` reference.

**Contract**: `HealthEndpointTests`, `ForwardedHeadersTests` and `DatabaseConfigurationTests` stay unchanged.

#### 4. Documentation

**File**: `CLAUDE.md`, `README.md`, `context/deployment/runbook.md`, `context/foundation/tech-stack.md`

**Intent**: Remove the description of Weather as the reference pattern, plus the `WeatherHubTests`, `/weatherforecast`, `/hubs/weather` and `WeatherForecast:RefreshIntervalSeconds` examples. The SignalR replica tripwire and the mention of SignalR as planned technology stay, because the stack still includes it.

**Contract**:
- CLAUDE.md, Project: the description without the Weather demo; Git workflow: a commit-message example without weather.
- CLAUDE.md, Commands: the `--filter` example names an existing class (`HealthEndpointTests` for now, `AuthEndpointsTests` from Phase 3).
- CLAUDE.md, Architecture, `Contracts` bullet: the rule without Weather.
- CLAUDE.md, Tests: the SignalR tip stays, worded as "when a hub returns".
- README: project status, endpoints table, configuration table, the sentence that the client talks to the API over HTTP and SignalR (SignalR is only planned now) and the project-structure line about SignalR hubs.
- Runbook, Tripwires: drop the line about a browser tab with a SignalR WebSocket keeping a replica running, since no hub remains; the `maxReplicas` tripwire stays.
- `tech-stack.md`, `realtime`: a note that the WeatherHub demo was removed in S-01 and its pattern stays in git history.

### Success Criteria:

#### Automated Verification:

- Solution builds: `dotnet build ZgloszeniaWspolnoty.slnx`
- Tests pass: `dotnet test ZgloszeniaWspolnoty.slnx`
- Style check passes: `dotnet format ZgloszeniaWspolnoty.slnx --verify-no-changes`
- No trace of the demo in code: `git grep -n -i -E "weather|SignalR.Client" -- src tests` returns nothing
- No trace of the demo in the docs: `git grep -n -i weather -- CLAUDE.md README.md context/deployment/runbook.md` returns nothing

#### Manual Verification:

- The client started locally loads without errors in the browser console, and the menu has no Weather item

**Implementation Note**: After completing this phase and all automated verification passes, pause here for manual confirmation from the human that the manual testing was successful before proceeding to the next phase.

---

## Phase 2: Accounts and migration

### Overview

Adds the Identity account model with three roles, the refresh-token table, an additive migration and a seeder that creates startup accounts from configuration.

### Changes Required:

#### 1. Roles in Contracts

**File**: `src/ZgloszeniaWspolnoty.Contracts/Auth/AppRoles.cs`

**Intent**: One source of role names for the API, the client and the seeder.

**Contract**: `public static class AppRoles` with constants `Resident = "Resident"`, `Staff = "Staff"`, `Manager = "Manager"`, plus `All` (the three). The Polish labels (Mieszkaniec, Pracownik administracji, Zarządca) live only in the client. Invariant: every account has exactly one role.

#### 2. Identity and refresh-token model

**File**: `src/ZgloszeniaWspolnoty.Infrastructure/Identity/AppUser.cs`, `src/ZgloszeniaWspolnoty.Infrastructure/Identity/RefreshToken.cs`, `src/ZgloszeniaWspolnoty.Infrastructure/Persistence/AppDbContext.cs`, `src/ZgloszeniaWspolnoty.Infrastructure/Persistence/Configurations/*`, `src/ZgloszeniaWspolnoty.Infrastructure/ZgloszeniaWspolnoty.Infrastructure.csproj`

**Intent**: `AppDbContext` derives from `IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>`. Roles enter the database as migration data, and refresh tokens are stored only as hashes.

**Contract**:
- `AppUser : IdentityUser<Guid>` with `DisplayName` (required, max 100 chars).
- `RefreshToken`: `Id` (Guid), `UserId` (FK to `AspNetUsers`, cascade delete), `FamilyId` (Guid, indexed), `TokenHash` (SHA-256 hex, 64 chars, unique index), `CreatedAt`, `ExpiresAt`, `RevokedAt` (nullable, a concurrency token: `IsConcurrencyToken()`, so two simultaneous refreshes with the same token can't both rotate it); `DbSet<RefreshToken> RefreshTokens`.
- Roles via `HasData` with constant `Id`, `Name`, `NormalizedName` and `ConcurrencyStamp` (see Critical Implementation Details).
- Package `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 10.0.15.

#### 3. Migration

**File**: `src/ZgloszeniaWspolnoty.Infrastructure/Persistence/Migrations/<timestamp>_AddIdentityAndRefreshTokens.cs` (+ Designer, snapshot)

**Intent**: Generate the migration with the CLAUDE.md command. It must be additive, because an API rollback runs the old code on the new schema.

**Contract**: Only `CreateTable`, `CreateIndex` and `InsertData` (roles). No `DropTable`, `DropColumn` or `AlterColumn` on existing objects.

#### 4. Startup account seeder

**File**: `src/ZgloszeniaWspolnoty.Infrastructure/Identity/SeedAccount.cs`, `src/ZgloszeniaWspolnoty.Infrastructure/Identity/AccountSeeder.cs`, `src/ZgloszeniaWspolnoty.Infrastructure/Identity/AccountSeederHostedService.cs`, `src/ZgloszeniaWspolnoty.Infrastructure/DependencyInjection.cs`

**Intent**: Create missing accounts from configuration at API startup, so startup accounts appear the same way locally and in production, without manual database access.

**Contract**:
- Section `SeedAccounts`: an array of `SeedAccount { Email, DisplayName, Role, Password }` at the section root. Production uses `SeedAccounts__0__Email`, …, with `Password` through `secretref:`.
- `AccountSeeder.SeedAsync(IReadOnlyList<SeedAccount> accounts, CancellationToken)` (scoped) gets the list as a parameter and doesn't read configuration. For each entry:
  - an account with that e-mail exists → log Information with the entry index and role, and skip, without changing its password, role or name. Never log the e-mail: with scale-to-zero the seeder runs at every cold start;
  - role not in `AppRoles.All` → log Error and skip;
  - otherwise `UserManager.CreateAsync(user, password)` with `UserName = Email` (password policy applies; only the unique `UserNameIndex` blocks a duplicate account, because `EmailIndex` isn't unique) + `AddToRoleAsync`. Identity errors are logged by code and entry index, never with the password or the e-mail, and the entry is skipped.
- An empty list returns immediately, without connecting to the database.
- `AccountSeederHostedService : BackgroundService` reads the list with `GetSection("SeedAccounts").Get<List<SeedAccount>>()` (a root array doesn't bind to an options class with properties), calls `SeedAsync` in a new DI scope, catches and logs exceptions, and doesn't block startup.
- Identity registration in `AddInfrastructure`:
  - `AddIdentityCore` + `AddRoles` + `AddEntityFrameworkStores` + `AddSignInManager`;
  - default Identity `PasswordOptions`: min. 6 characters, upper- and lower-case letter, digit, non-alphanumeric;
  - `LockoutOptions`: 5 attempts, 5 minutes, `AllowedForNewUsers = true`;
  - `User.RequireUniqueEmail = true`.

#### 6. Amendment (2026-12-06): `identity` schema

**File**: `src/ZgloszeniaWspolnoty.Infrastructure/Identity/IdentitySchema.cs`, `src/ZgloszeniaWspolnoty.Infrastructure/Persistence/AppDbContext.cs` or `src/ZgloszeniaWspolnoty.Infrastructure/Persistence/Configurations/*`, `src/ZgloszeniaWspolnoty.Infrastructure/Persistence/Migrations/<timestamp>_AddIdentityAndRefreshTokens.cs` (+ Designer, snapshot), `README.md`

**Intent**: Put the accounts module's tables in their own schema (see "Accounts module" in Implementation Approach), while `AddIdentityAndRefreshTokens` has not left the feature branch (commit 88f424f, not on `main`, never applied to Azure SQL). The migration is regenerated under the same name instead of adding a second one that moves tables.

**Contract**:
- `public static class IdentitySchema { public const string Name = "identity"; }` in `Infrastructure/Identity`.
- All Identity tables and `RefreshTokens` are mapped to `identity.<same table name>` (see Critical Implementation Details). Table, column and index names don't change.
- Regeneration: locally `dotnet ef database update InitialCreate`, then `dotnet ef migrations remove`, then `dotnet ef migrations add AddIdentityAndRefreshTokens` (CLAUDE.md commands). The new migration starts with `EnsureSchema("identity")`, and every `CreateTable`/`CreateIndex`/`InsertData` carries `schema: "identity"`.
- The migration is still additive against `main`: `EnsureSchema`, `CreateTable`, `CreateIndex`, `InsertData` only. `__EFMigrationsHistory` stays in `dbo`.
- Permissions don't change: the CI identity's `db_ddladmin` covers `CREATE SCHEMA`, and the API identity's `db_datareader`/`db_datawriter` are database-wide, so they cover the new schema.
- README: a developer who applied the old migration locally reverts it first (`dotnet ef database update InitialCreate`), or recreates the local database.
- `AccountSeederTests` and the rest of the suite pass unchanged (Testcontainers starts from an empty database).

#### 5. Seeder tests and local setup

**File**: `tests/ZgloszeniaWspolnoty.Api.IntegrationTests/AccountSeederTests.cs`, `tests/ZgloszeniaWspolnoty.Api.IntegrationTests/ApiFactory.cs`, `README.md`

**Intent**: Test the seeder directly: resolve `AccountSeeder` from a scope of `factory.Services` and pass each test's entries to `SeedAsync`, without `WithWebHostBuilder`. `ApiFactory` removes the `AccountSeederHostedService` registration (`ConfigureTestServices`, only that descriptor), so no test host seeds in the background. That rules out both a race with the test and the developer's `SeedAccounts` from user-secrets, which test hosts load because they run in Development. Document local startup accounts.

**Contract**:
- Tests (each with unique e-mails, because the database is shared):
  - creates an account with its role;
  - a second run with a different password doesn't change the password;
  - skips an entry whose password breaks the policy and still creates the next one;
  - skips an unknown role;
  - an empty list doesn't throw.
- README, section "Uruchomienie":
  - `dotnet ef database update`;
  - loading synthetic accounts into user-secrets in one command from a JSON file on stdin (`dotnet user-secrets set` reads JSON from standard input), with an example of three accounts, one per role;
  - the example file stays outside the repo, or is committed only as a template without passwords.

### Success Criteria:

#### Automated Verification:

- Model matches migrations: `dotnet ef migrations has-pending-model-changes --project src/ZgloszeniaWspolnoty.Infrastructure --startup-project src/ZgloszeniaWspolnoty.Api`
- Migration applies locally: `dotnet ef database update --project src/ZgloszeniaWspolnoty.Infrastructure --startup-project src/ZgloszeniaWspolnoty.Api`
- Seeder tests pass: `dotnet test ZgloszeniaWspolnoty.slnx --filter "FullyQualifiedName~AccountSeederTests"`
- All tests pass: `dotnet test ZgloszeniaWspolnoty.slnx`
- Style check passes: `dotnet format ZgloszeniaWspolnoty.slnx --verify-no-changes`

#### Manual Verification:

- Migration review: only table and index creation plus the role inserts, with no drops or changes to existing objects
- Locally, after starting the API with accounts in user-secrets, the seeder logs show three accounts created, and a second start shows them skipped
- After the schema amendment: the regenerated migration creates schema `identity` and puts every Identity table and `RefreshTokens` in it; nothing is created in `dbo` except the existing `__EFMigrationsHistory`

**Implementation Note**: After completing this phase and all automated verification passes, pause here for manual confirmation from the human that the manual testing was successful before proceeding to the next phase.

---

## Phase 3: Authentication API

### Overview

Issues and validates JWTs, exposes login, refresh, logout and `/api/me`, and protects every endpoint by default.

### Changes Required:

#### 1. Auth contracts

**File**: `src/ZgloszeniaWspolnoty.Contracts/Auth/LoginRequest.cs`, `RefreshRequest.cs`, `AuthResponse.cs`, `CurrentUserDto.cs`, `AuthRoutes.cs`

**Intent**: DTOs and routes shared by API and client, so the two can't drift (CLAUDE.md rule).

**Contract**:
- `LoginRequest`: a class, not a positional record, with `Email` and `Password` as `{ get; set; }` properties and `[Required]` / `[EmailAddress]` (Polish messages) on the properties, like today's `WeatherForecast`. Phase 4 binds it two-way in `EditForm`: `@bind-Value` doesn't compile against init-only properties (CS8852), Blazor's `DataAnnotationsValidator` doesn't see attributes on record parameters, and MVC rejects `[property: …]` validation attributes on records. The other DTOs stay positional records.
- `RefreshRequest(RefreshToken)`, also used for logout.
- `AuthResponse(AccessToken, AccessTokenExpiresAt, RefreshToken, User)`.
- `CurrentUserDto(Email, DisplayName, Role)`.
- `AuthRoutes`: `Login = "api/auth/login"`, `Refresh = "api/auth/refresh"`, `Logout = "api/auth/logout"`, `Me = "api/me"`.

#### 2. Application and Infrastructure services

**File**: `src/ZgloszeniaWspolnoty.Application/Auth/IAuthService.cs`, `src/ZgloszeniaWspolnoty.Application/Auth/AuthResult.cs`, `src/ZgloszeniaWspolnoty.Infrastructure/Identity/JwtOptions.cs`, `src/ZgloszeniaWspolnoty.Infrastructure/Identity/TokenService.cs`, `src/ZgloszeniaWspolnoty.Infrastructure/Identity/AuthService.cs`, `src/ZgloszeniaWspolnoty.Application/Class1.cs` (delete)

**Intent**: Sign-in and rotation logic lives in Infrastructure behind an Application interface. Issuing a token pair happens in one place (`ITokenService`), so a future Google sign-in uses the same path.

**Contract**:
- `IAuthService`: `LoginAsync(LoginRequest, ct)`, `RefreshAsync(string refreshToken, ct)`, `LogoutAsync(string refreshToken, ct)`.
- `AuthResult`: `Success(AuthResponse)` | `InvalidCredentials` | `LockedOut` | `InvalidToken`.
- `JwtOptions` (section `Jwt`, `ValidateDataAnnotations` + `ValidateOnStart`):
  - `Issuer`, `Audience` (in `appsettings.json`);
  - `SigningKey` (required, min. 32 chars; user-secrets / Container Apps secret);
  - `AccessTokenMinutes` = 15, `RefreshTokenHours` = 12.
- Access token: HS256 with claims `sub` (Id), `email`, `name` (DisplayName), `role`, `jti`.
- Refresh token: 32 random bytes (base64url); the database stores only its SHA-256 hash.
- Login:
  - unknown e-mail or wrong password → `InvalidCredentials`;
  - locked out → `LockedOut`;
  - success → a new token family.
- Refresh:
  - unknown or expired token → `InvalidToken`. A locked-out account is not checked: anyone who knows the e-mail can trigger a lockout with failed sign-ins, and that must not end an active session (S-12 adds the check for an account blocked by staff, FR-027);
  - revoked token → revoke the whole family (reuse detection) and return `InvalidToken`;
  - valid → revoke the old token and issue a new one in the same family, valid 12 h from issue;
  - a concurrency conflict on `RevokedAt` (another request rotated the token first) → treat it as reuse: revoke the family and return `InvalidToken`.
- Logout revokes the family of the given token; an unknown token is not an error.
- Time comes from `TimeProvider` (`TimeProvider.System` registered), so tests can move the clock.

#### 3. API configuration and controllers

**File**: `src/ZgloszeniaWspolnoty.Api/Program.cs`, `src/ZgloszeniaWspolnoty.Api/Controllers/AuthController.cs`, `src/ZgloszeniaWspolnoty.Api/Controllers/MeController.cs`, `src/ZgloszeniaWspolnoty.Api/appsettings.json`, `src/ZgloszeniaWspolnoty.Api/ZgloszeniaWspolnoty.Api.csproj`, `src/ZgloszeniaWspolnoty.Api/ZgloszeniaWspolnoty.Api.http`

**Intent**: Turn on JwtBearer authentication and a "require authenticated user" fallback policy, so every future endpoint is protected without anyone remembering `[Authorize]` (PRD: "every data access point is protected").

**Contract**:
- Package `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15.
- `AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(...)`, validating issuer, audience, key and lifetime (see Critical Implementation Details).
- `AddAuthorizationBuilder().SetFallbackPolicy(RequireAuthenticatedUser)`.
- Pipeline: `UseAuthentication()` before `UseAuthorization()`, after `UseCors`.
- `/health` and `MapOpenApi()` get `.AllowAnonymous()`.
- `POST /api/auth/login`, `POST /api/auth/refresh` and `POST /api/auth/logout` are `[AllowAnonymous]`. Responses:

  | Result | Response |
  | --- | --- |
  | login/refresh success | 200 `AuthResponse` |
  | `InvalidCredentials` | 401 ProblemDetails, title "Nieprawidłowy e-mail lub hasło." |
  | `LockedOut` | 401 ProblemDetails, title "Zbyt wiele nieudanych prób. Spróbuj ponownie za kilka minut." |
  | `InvalidToken` | 401 ProblemDetails, title "Sesja wygasła. Zaloguj się ponownie." |
  | invalid input | 400 ValidationProblem |
  | logout (always) | 204 |

- `GET /api/me` (authenticated) → 200 `CurrentUserDto` built from claims.
- `.http`: the login → me → refresh → logout sequence.

#### 4. Integration tests

**File**: `tests/ZgloszeniaWspolnoty.Api.IntegrationTests/ApiFactory.cs`, `tests/ZgloszeniaWspolnoty.Api.IntegrationTests/AuthEndpointsTests.cs`, `tests/ZgloszeniaWspolnoty.Api.IntegrationTests/AuthConfigurationTests.cs`, `tests/ZgloszeniaWspolnoty.Api.IntegrationTests/TestUsers.cs`

**Intent**: Cover sign-in, rotation and endpoint protection on a real database.

**Contract**:
- `ApiFactory` sets a test `Jwt:SigningKey` through `UseSetting`; without it, `ValidateOnStart` breaks every test.
- `TestUsers` creates an account with a unique e-mail through `UserManager` from `factory.Services`.
- Tests:
  - a valid sign-in returns tokens and the role;
  - a wrong password and an unknown e-mail return the same 401;
  - 5 failed attempts lock the account, after which the correct password gets a 401 with the lockout message;
  - an empty e-mail → 400;
  - `/api/me` without a token → 401, with a token → 200 with the user's data;
  - a token signed with another key → 401;
  - refresh returns a new pair, and the old refresh token is rejected;
  - reusing the old token also revokes the new one (family);
  - refresh after 12 h is rejected (`FakeTimeProvider` from `Microsoft.Extensions.TimeProvider.Testing`);
  - logout revokes the refresh token;
  - `/health` still works anonymously;
  - startup without `Jwt:SigningKey` throws `OptionsValidationException`.

#### 5. Documentation

**File**: `CLAUDE.md`, `README.md`

**Intent**: Authentication moves from "planned" to the architecture description.

**Contract**:
- CLAUDE.md:
  - an Architecture bullet on JWT, the fallback policy (new endpoints are protected; anonymous ones need an explicit `[AllowAnonymous]`), roles in `Contracts/Auth/AppRoles` and the seeder;
  - Identity/JWT removed from the "Planned" list;
  - the `--filter` example → `AuthEndpointsTests`.
- README:
  - endpoints table (`/api/auth/*`, `/api/me`);
  - configuration table: `Jwt:*`, `SeedAccounts`, and where the secrets live;
  - local `dotnet user-secrets set Jwt:SigningKey …`.

### Success Criteria:

#### Automated Verification:

- Auth tests pass: `dotnet test ZgloszeniaWspolnoty.slnx --filter "FullyQualifiedName~AuthEndpointsTests|FullyQualifiedName~AuthConfigurationTests"`
- All tests pass: `dotnet test ZgloszeniaWspolnoty.slnx`
- Model matches migrations: `dotnet ef migrations has-pending-model-changes --project src/ZgloszeniaWspolnoty.Infrastructure --startup-project src/ZgloszeniaWspolnoty.Api`
- Style check passes: `dotnet format ZgloszeniaWspolnoty.slnx --verify-no-changes`

#### Manual Verification:

- The `ZgloszeniaWspolnoty.Api.http` sequence (login → me → refresh → logout) works locally with a seeded account

**Implementation Note**: After completing this phase and all automated verification passes, pause here for manual confirmation from the human that the manual testing was successful before proceeding to the next phase.

---

## Phase 4: MudBlazor client, sign-in and role screens

### Overview

Replaces the Bootstrap template with a MudBlazor layout and adds the sign-in page, session state in sessionStorage, automatic token attachment and refresh, and role-protected screens.

### Changes Required:

#### 1. MudBlazor instead of the template

**File**: `src/ZgloszeniaWspolnoty.Client/ZgloszeniaWspolnoty.Client.csproj`, `wwwroot/index.html`, `wwwroot/css/app.css`, `wwwroot/lib/bootstrap/` (delete), `Layout/NavMenu.razor` + `.razor.css` (delete), `Layout/MainLayout.razor.css` (delete), `Pages/Counter.razor` and `Pages/Home.razor` (delete), `_Imports.razor`, `Components/ApiStatusAlert.razor`

**Intent**: One component library, per the 2026-12-04 decision; no Bootstrap and no hand-written CSS.

**Contract**:
- Packages: `MudBlazor` pinned exactly at 9.14.0, `Microsoft.AspNetCore.Components.Authorization` 10.0.15, `Microsoft.Extensions.Http` 10.0.x (for `AddHttpClient`).
- `index.html`: `lang="pl"`, title "Zgłoszenia Wspólnoty", MudBlazor CSS/JS from `_content/MudBlazor/`, no external fonts.
- `app.css` keeps only the loading styles and `#blazor-error-ui`.
- `ApiStatusAlert` rewritten with `MudAlert` + `MudButton`, same behaviour.

#### 2. Session, tokens and authentication state

**File**: `src/ZgloszeniaWspolnoty.Client/Auth/SessionStore.cs`, `Auth/AuthSession.cs`, `Auth/JwtAuthenticationStateProvider.cs`, `Auth/BearerTokenHandler.cs`, `Auth/AuthApiClient.cs`, `Program.cs`

**Intent**: The client keeps the session in sessionStorage (until the tab closes), attaches the token to requests, refreshes it silently when it expires, and signs the user out when a refresh fails.

**Contract**:
- `SessionStore` reads and writes `sessionStorage` (through `IJSRuntime`, no extra packages): the access token, its expiry, the refresh token and `CurrentUserDto`.
- `AuthSession` (singleton) handles sign-in, sign-out and serialized refresh (see Critical Implementation Details).
- `JwtAuthenticationStateProvider` builds the `ClaimsPrincipal` from the stored `CurrentUserDto` (claims `name`, `email`, `role`) and notifies on sign-in and sign-out.
- `BearerTokenHandler : DelegatingHandler`:
  - refreshes the token 30 s before it expires;
  - adds `Authorization: Bearer`;
  - on a 401, tries one refresh and retries the request once;
  - when the refresh fails, clears the session and navigates to `/logowanie`.
- `AuthApiClient` uses an HTTP client **without** the handler, to avoid recursion.
- Verification limit: S-01 can't exercise the serialized refresh or the 401 → refresh → retry path, because each role screen makes one protected call (`GET /api/me`) and `ApiStatusAlert` uses the plain client. Step 4.10 covers only the refresh before a request, and the manual failed-refresh check (4.13) covers the sign-out. The plan of the first slice whose screen makes parallel protected calls adds a test for both paths.
- `Program.cs` registers:
  - `AddMudServices`, `AddAuthorizationCore`, `AddCascadingAuthenticationState`;
  - a named client `"Api"` with `BearerTokenHandler`;
  - a plain client for `/health` and auth;
  - the session services as singletons.
- The `ApiBaseAddress` check stays unchanged.

#### 3. Routing, layout and pages

**File**: `src/ZgloszeniaWspolnoty.Client/App.razor`, `Layout/MainLayout.razor`, `Components/RedirectToLogin.razor`, `Pages/Login.razor`, `Pages/Index.razor`, `Pages/ResidentHome.razor`, `Pages/ManagerHome.razor`, `Pages/StaffHome.razor`, `Pages/AccessDenied.razor`, `Pages/NotFound.razor`

**Intent**: Each role lands on its own screen after sign-in; routes are role-protected, and the screens prove the protected API works.

**Contract**:
- `App.razor`: `AuthorizeRouteView`. Signed out → `RedirectToLogin` (`/logowanie?returnUrl=…`); signed in without permission → "Brak dostępu" content.
- `MainLayout`: `MudLayout` with a `MudAppBar` titled "Zgłoszenia Wspólnoty". When signed in, it shows `DisplayName`, the Polish role label and a "Wyloguj" button (icon only on narrow screens). `MudMainContent` with `MudContainer`, and `ApiStatusAlert` at the top of the content.
- Routes:
  - `/` redirects by role: Resident → `/zgloszenia`, Manager → `/kolejka`, Staff → `/administracja`, signed out → `/logowanie`;
  - `/logowanie` (anonymous):
    - `EditForm` + `DataAnnotationsValidator` on `LoginRequest`, with MudBlazor fields (e-mail with `InputType.Email`, password);
    - the button shows progress while the request runs;
    - a `MudAlert` with the ProblemDetails `title`;
    - an already signed-in user is redirected at once;
    - `returnUrl` is accepted only as a local path (starts with `/` and not `//`), otherwise `/`;
  - `/zgloszenia` (`[Authorize(Roles = AppRoles.Resident)]`), `/kolejka` (Manager), `/administracja` (Staff): a "Witaj, {DisplayName}" greeting from `GET /api/me` through the `"Api"` client, and an empty state describing what is coming;
  - `/brak-dostepu`: a page linking to the user's own role screen;
  - `NotFound` in Polish, built with MudBlazor.
- Sign-out: `POST /api/auth/logout` (a network error doesn't block it), clear the session, go to `/logowanie`.

#### 4. Documentation

**File**: `CLAUDE.md`, `README.md`

**Intent**: Describe the finished MudBlazor migration and the client token flow.

**Contract**:
- CLAUDE.md: remove "migrating the client from Bootstrap to MudBlazor" from "Planned"; add a short note on `AuthSession` and `BearerTokenHandler`, and the rule that protected API calls go through the `"Api"` client.
- README: the screens, and signing in locally with seeded accounts.

### Success Criteria:

#### Automated Verification:

- Solution builds: `dotnet build ZgloszeniaWspolnoty.slnx`
- All tests pass: `dotnet test ZgloszeniaWspolnoty.slnx`
- Style check passes: `dotnet format ZgloszeniaWspolnoty.slnx --verify-no-changes`
- Client publishes: `dotnet publish src/ZgloszeniaWspolnoty.Client -c Release -o publish/client`
- No Bootstrap in the client: `git grep -n -i bootstrap -- src/ZgloszeniaWspolnoty.Client` returns nothing

#### Manual Verification:

- Signing in with each of the three roles locally leads to the right screen, with the greeting from `/api/me`
- A wrong password shows a message, and after 5 attempts the lockout message appears
- F5 keeps the session, and closing the tab and reopening the app requires signing in again
- Another role's screen shows "Brak dostępu", and a signed-out user opening `/zgloszenia` goes to `/logowanie` and returns to `/zgloszenia` after sign-in
- With `Jwt:AccessTokenMinutes=1` locally, the screen still loads data after 2 minutes (silent refresh, one refresh request in the Network tab)
- The 360 px view (DevTools phone mode) is readable, with no horizontal scrolling
- Sign-out returns to `/logowanie`, and the back button doesn't show a protected screen
- A failed refresh signs the user out: with `Jwt:AccessTokenMinutes=1`, sign in, send `POST /api/auth/logout` with the refresh token copied from sessionStorage (through `ZgloszeniaWspolnoty.Api.http`), wait 2 minutes and reload the role screen; the app lands on `/logowanie`

**Implementation Note**: After completing this phase and all automated verification passes, pause here for manual confirmation from the human that the manual testing was successful before proceeding to the next phase.

---

## Phase 5: Production rollout

### Overview

Prepares the Container Apps secrets (with approval, before the merge), extends the runbook and confirms sign-in works in production on a phone.

### Changes Required:

#### 1. Container App secrets and environment variables (Azure change, with approval)

**File**: no repo changes; commands prepared in the runbook

**Intent**: The new image needs the JWT key and the startup account list before it goes live.

**Contract**:
- The agent prepares the commands and runs them only after the user explicitly approves each change:
  - `az containerapp secret set` for `jwt-signing-key` (generated with `openssl rand -base64 48`) and for the startup account passwords (`seed-password-0`, …);
  - `az containerapp update --set-env-vars` with `Jwt__SigningKey=secretref:jwt-signing-key`, `SeedAccounts__N__Email`, `SeedAccounts__N__DisplayName`, `SeedAccounts__N__Role`, `SeedAccounts__N__Password=secretref:seed-password-N`.
- The user enters the startup passwords in a separate terminal, not with the `!` prefix, which records the whole command line in the conversation: `read -s PW`, then `az containerapp secret set -n $APP -g $RG --secrets seed-password-N="$PW"`, then `unset PW`. The password stays out of both the conversation and the shell history.
- Everything is set **before** the PR is merged to `main`.
- The startup account list (e-mails, names, roles) comes from the user.

#### 2. Runbook and deployment docs

**File**: `context/deployment/runbook.md`, `README.md`

**Intent**: Document the auth secrets and the startup-account procedure, so they can be recreated and rotated.

**Contract**:
- Runbook, secrets section:
  - `jwt-signing-key`: rotating it invalidates access tokens only. Signed-in users stay signed in, because the client refreshes silently with a refresh token, which doesn't depend on the key. Ending every session means revoking the refresh tokens. Needs approval;
  - startup accounts: the seeder creates only missing accounts and never changes passwords;
  - retiring the password secrets once the accounts exist, in the order Learn gives (manage-secrets): remove all `SeedAccounts__*` env vars → wait until the new revision is healthy and the old one is deactivated → remove the `seed-password-N` secrets. Deleting is a human-only action;
  - the "secrets before the merge" order.
- README: the configuration table gains the production sources of `Jwt__SigningKey` and `SeedAccounts__*`.

### Success Criteria:

#### Automated Verification:

- The deploy after the merge succeeds (migrate, deploy-api with smoke test, deploy-client): `gh run watch <id> --exit-status`
- Production `/health` returns `Healthy`: `curl -sf https://$FQDN/health`
- Production `/api/me` without a token returns 401: `curl -s -o /dev/null -w "%{http_code}" https://$FQDN/api/me`

#### Manual Verification:

- The user approved and set the secrets and environment variables before the merge
- Signing in on a phone in production with each role leads to the right screen, and sign-out works
- Container App logs show the seeder creating the startup accounts and contain no passwords (nor e-mail addresses, per Phase 2 §4)
- The decision to delete the startup password secrets is made and carried out, or consciously deferred

**Implementation Note**: After completing this phase and all automated verification passes, pause here for manual confirmation from the human.

---

## Testing Strategy

### Unit Tests:

- No new domain rules, so `Domain.Tests` stays unchanged. Token logic is tested through integration tests on a real database, because its core is EF queries and transactions.

### Integration Tests:

- `AccountSeederTests`: creation, idempotency (no password overwrite), skipping bad entries, empty list.
- `AuthEndpointsTests`:
  - login (success, wrong credentials, lockout, validation);
  - `/api/me` (with and without a token, wrong signature);
  - refresh (rotation, reuse, expiry with `FakeTimeProvider`);
  - logout;
  - anonymous `/health`.
- `AuthConfigurationTests`: startup without `Jwt:SigningKey` throws.
- The existing `/health`, forwarded-headers and database-configuration tests still pass.

### Manual Testing Steps:

1. Locally: `docker compose up -d`, `dotnet ef database update`, accounts and the JWT key in user-secrets, start the API and the client.
2. Sign in with each role; check the screen and "Brak dostępu" on other roles' routes.
3. Wrong password 5 times → lockout message; after 5 minutes sign-in works.
4. F5 (session stays), close the tab (session ends), `AccessTokenMinutes=1` (silent refresh), logout through the `.http` file and a reload (failed refresh → `/logowanie`).
5. 360 px phone mode in DevTools.
6. Production on a real phone after the deploy.

## Performance Considerations

None significant. Sign-in is one lookup by e-mail plus a password hash check (PBKDF2 in Identity). Refresh is a lookup on the unique `TokenHash` index. Revoked tokens stay in the table; at the scale of one community, cleanup isn't needed in the MVP.

## Migration Notes

- `AddIdentityAndRefreshTokens` is additive: it creates schema `identity`, the Identity tables and `RefreshTokens` in it, and inserts three roles. It was regenerated once on the feature branch (2026-12-06) to add the schema, before it ever reached `main`. Rolling back the API image leaves the tables, which the old code ignores.
- In production it is applied only by the `migrate` job in `deploy.yml`, never by hand.
- Startup accounts are not in the migration. The seeder creates them from configuration, because passwords must not reach the repo.

## References

- Roadmap: `context/foundation/roadmap.md` (S-01, Change ID `resident-login`), GitHub issue #18
- PRD: `context/foundation/prd.md` (FR-002, NFR, Access Control)
- Stack decisions: `context/foundation/tech-stack.md` (`auth_strategy`, `accounts_module`, `ui_library`)
- Previous change (database, migrations, tests): `context/changes/sql-walking-skeleton/plan.md`
- Options with `ValidateOnStart` pattern: `src/ZgloszeniaWspolnoty.Infrastructure/DependencyInjection.cs:14-17`
- Startup-without-config test pattern: `tests/ZgloszeniaWspolnoty.Api.IntegrationTests/DatabaseConfigurationTests.cs:11-17`
- Production procedures and approvals: `context/deployment/runbook.md`

## Progress

> Convention: `- [ ]` pending, `- [x]` done. Append ` — <commit sha>` when a step lands. Do not rename step titles. See `references/progress-format.md`.

### Phase 1: Remove the Weather demo

#### Automated

- [x] 1.1 Solution builds: `dotnet build ZgloszeniaWspolnoty.slnx` — eab74a1
- [x] 1.2 Tests pass: `dotnet test ZgloszeniaWspolnoty.slnx` — eab74a1
- [x] 1.3 Style check passes: `dotnet format ZgloszeniaWspolnoty.slnx --verify-no-changes` — eab74a1
- [x] 1.4 No trace of the demo in code: `git grep -n -i -E "weather|SignalR.Client" -- src tests` returns nothing — eab74a1
- [x] 1.6 No trace of the demo in the docs: `git grep -n -i weather -- CLAUDE.md README.md context/deployment/runbook.md` returns nothing — eab74a1

#### Manual

- [x] 1.5 The client started locally loads without errors in the browser console, and the menu has no Weather item — eab74a1

### Phase 2: Accounts and migration

#### Automated

- [x] 2.1 Model matches migrations: `dotnet ef migrations has-pending-model-changes` — 88f424f
- [x] 2.2 Migration applies locally: `dotnet ef database update` — 88f424f
- [x] 2.3 Seeder tests pass: `dotnet test ZgloszeniaWspolnoty.slnx --filter "FullyQualifiedName~AccountSeederTests"` — 88f424f
- [x] 2.4 All tests pass: `dotnet test ZgloszeniaWspolnoty.slnx` — 88f424f
- [x] 2.5 Style check passes: `dotnet format ZgloszeniaWspolnoty.slnx --verify-no-changes` — 88f424f
- [x] 2.8 Schema amendment: regenerated migration matches the model: `dotnet ef migrations has-pending-model-changes` — ed4fbfa
- [x] 2.9 Schema amendment: regenerated migration applies locally after reverting to `InitialCreate`: `dotnet ef database update` — ed4fbfa
- [x] 2.10 Schema amendment: all tests pass: `dotnet test ZgloszeniaWspolnoty.slnx` — ed4fbfa
- [x] 2.11 Schema amendment: style check passes: `dotnet format ZgloszeniaWspolnoty.slnx --verify-no-changes` — ed4fbfa

#### Manual

- [x] 2.6 Migration review: only table and index creation plus the role inserts — 88f424f
- [x] 2.7 Seeder logs show three accounts created on the first start and skipped on the second — 88f424f
- [x] 2.12 Schema amendment: migration review shows `EnsureSchema("identity")`, every Identity table and `RefreshTokens` in `identity`, nothing new in `dbo` — ed4fbfa

### Phase 3: Authentication API

#### Automated

- [x] 3.1 Auth tests pass: `dotnet test ZgloszeniaWspolnoty.slnx --filter "FullyQualifiedName~AuthEndpointsTests|FullyQualifiedName~AuthConfigurationTests"` — 00c2c34
- [x] 3.2 All tests pass: `dotnet test ZgloszeniaWspolnoty.slnx` — 00c2c34
- [x] 3.3 Model matches migrations: `dotnet ef migrations has-pending-model-changes` — 00c2c34
- [x] 3.4 Style check passes: `dotnet format ZgloszeniaWspolnoty.slnx --verify-no-changes` — 00c2c34

#### Manual

- [x] 3.5 The `ZgloszeniaWspolnoty.Api.http` sequence (login → me → refresh → logout) works locally with a seeded account — 00c2c34

### Phase 4: MudBlazor client, sign-in and role screens

#### Automated

- [x] 4.1 Solution builds: `dotnet build ZgloszeniaWspolnoty.slnx` — abb625b
- [x] 4.2 All tests pass: `dotnet test ZgloszeniaWspolnoty.slnx` — abb625b
- [x] 4.3 Style check passes: `dotnet format ZgloszeniaWspolnoty.slnx --verify-no-changes` — abb625b
- [x] 4.4 Client publishes: `dotnet publish src/ZgloszeniaWspolnoty.Client -c Release -o publish/client` — abb625b
- [x] 4.5 No Bootstrap in the client: `git grep -n -i bootstrap -- src/ZgloszeniaWspolnoty.Client` returns nothing — abb625b

#### Manual

- [x] 4.6 Signing in with each of the three roles leads to the right screen with the greeting from `/api/me` — abb625b
- [x] 4.7 A wrong password shows a message, and after 5 attempts the lockout message — abb625b
- [x] 4.8 F5 keeps the session, and closing the tab requires signing in again — abb625b
- [x] 4.9 Another role's screen shows "Brak dostępu", and a signed-out user returns to the requested URL after sign-in — abb625b
- [x] 4.10 Silent token refresh works with `Jwt:AccessTokenMinutes=1` — abb625b
- [x] 4.11 The 360 px view is readable, with no horizontal scrolling — abb625b
- [x] 4.12 Sign-out returns to `/logowanie`, and the back button doesn't show a protected screen — abb625b
- [x] 4.13 A failed refresh signs the user out and lands on `/logowanie` — abb625b

### Phase 5: Production rollout

#### Automated

- [x] 5.1 The deploy after the merge succeeds: `gh run watch <id> --exit-status`
- [x] 5.2 Production `/health` returns `Healthy`
- [x] 5.3 Production `/api/me` without a token returns 401

#### Manual

- [x] 5.4 The user approved and set the secrets and environment variables before the merge — 0e4d15d
- [x] 5.5 Signing in on a phone in production with each role leads to the right screen, and sign-out works
- [x] 5.6 Container App logs show the seeder creating the startup accounts and contain no passwords
- [x] 5.7 The decision to delete the startup password secrets is made and carried out, or consciously deferred
