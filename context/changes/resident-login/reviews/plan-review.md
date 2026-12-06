<!-- PLAN-REVIEW-REPORT -->
# Plan Review: Sign in to seeded accounts (S-01)

- **Plan**: context/changes/resident-login/plan.md
- **Mode**: Deep
- **Date**: 2026-12-06
- **Verdict**: REVISE (before triage) → SOUND (after fixes)
- **Findings**: 0 critical, 4 warnings, 2 observations

## Verdicts

| Dimension | Verdict |
|-----------|---------|
| End-State Alignment | PASS |
| Lean Execution | PASS |
| Architectural Fitness | PASS |
| Blind Spots | WARNING |
| Plan Completeness | WARNING |

## Grounding
36/36 paths ✓ (new files correctly absent), 9/9 symbols ✓ (two line numbers off by 1–2: `Program.cs:84` is line 82, `Client/Program.cs:20` is line 19), 5/5 package versions ✓, brief↔plan ✓, Progress ✓ (5 phases, 36 steps, one per success criterion).

Verified and correct:
- `AddIdentityCore` with `CheckPasswordSignInAsync` works without cookies. `MapInboundClaims = false` with `RoleClaimType = "role"` fits JwtBearer.
- The constant `ConcurrencyStamp` is required. `IdentityRole` assigns a random GUID (`IdentityRole.cs:75`), and since EF Core 9 `MigrateAsync` in `ApiFactory` throws when the model differs from the migrations.
- `deploy.yml` changes only the image, so env vars and secrets set by hand survive deploys. Without the JWT key the smoke test fails and the job rolls back, as the plan says.
- Probes and the smoke test use `/health`, so `/health` needs `AllowAnonymous()` and a test. The plan has both.
- `navigationFallback` exists and there is no CSP header, so the new routes and MudBlazor's inline styles work.
- The client's session state is rightly a singleton, because `IHttpClientFactory` builds handlers in their own DI scope.
- NuGet: MudBlazor 9.14.0 is the newest version and has a net10.0 group. JwtBearer, Identity.EntityFrameworkCore, Components.Authorization and Extensions.Http 10.0.15 are the newest 10.0.x.
- `AGENTS.md` is a symlink to `CLAUDE.md`, so it needs no separate update.

Minor notes (no separate finding):
- `SeedAccounts` is an array at the section root, so an options class with a list property won't bind it. The simplest way is `GetSection("SeedAccounts").Get<List<SeedAccount>>()`, which fits the F1 fix.
- Read `Jwt:SigningKey` inside the `AddJwtBearer` callback, not at registration. CI's `has-pending-model-changes` and the deploy's `migrations bundle` build the host without secrets, and local step 3.3 won't notice because user-secrets hold the key.
- `Microsoft.Extensions.TimeProvider.Testing` has no version in the plan, and the test csproj isn't in Phase 3's file list. The newest stable version is 11.0.1 (it has net10.0); the newest 10.x is 10.11.1.
- The plan assumes one PR ("before the PR is merged"), and `/10x-implement` only commits, so say it explicitly. With per-phase PRs, the JWT secret must be set before the PR with Phase 3 merges.

## Findings

### F1 — Seeder tests race the hosted service and read user-secrets

- **Severity**: ⚠️ WARNING
- **Impact**: 🔎 MEDIUM — real tradeoff; pause to reason through it
- **Dimension**: Blind Spots
- **Location**: Phase 2 §4–5; Key Discoveries
- **Detail**: The plan sets the seeder tests' configuration through `WithWebHostBuilder` and says there is "no race against the hosted service". But `WithWebHostBuilder` builds and starts a new host, and its `AccountSeederHostedService` immediately seeds the same entries in the background. When two `CreateAsync` calls for one e-mail overlap, the loser gets an unhandled `DbUpdateException`: `UserValidator` checks the name before the insert, and `UserStore.CreateAsync` doesn't catch the exception. A role assertion can also run before the host's `AddToRoleAsync`. The tests become flaky, and the `test` job in `deploy.yml` gates the deploy. Second, `ApiFactory` runs in Development (`ApiFactory.cs:10-13`, `UserSecretsId` in `Api.csproj`), so locally every test host reads `SeedAccounts` from user-secrets, which the Phase 2 README tells the developer to fill. Configuration arrays merge by index (reproduced: entries 1–2 from user-secrets join the test's entry 0), so the "empty list" test isn't empty locally. The unreachable-database hosts in `HealthEndpointTests` also seed in the background, which Key Discoveries meant to avoid. `UserManager` passes `CancellationToken.None` to the store, so such a host can't stop the seeder quickly at shutdown. CI has no user-secrets, so the tests check different things locally and in CI.
- **Fix**: `ApiFactory` removes the `AccountSeederHostedService` registration (`ConfigureTestServices`, only that descriptor). The seeder takes its list explicitly: `SeedAsync(IReadOnlyList<SeedAccount>, ct)`. The hosted service passes the list from configuration, and the tests pass their own, without `WithWebHostBuilder`. Add `UserName = Email` to the contract (only `UserNameIndex` is unique; `EmailIndex` isn't).
  - Strength: The tests are deterministic, user-secrets don't leak in, and hosts without a database never touch it.
  - Tradeoff: The startup trigger itself has no automated test (manual steps 2.7 and 5.6 remain).
  - Confidence: HIGH — the array merge was reproduced, and the loser's exception was confirmed in the Identity source.
  - Blind spot: None significant.
- **Decision**: FIXED (Fix in plan). Phase 2 §4–5: `SeedAsync` takes the list, `ApiFactory` removes the hosted service, `UserName = Email`.

### F2 — Parallel refresh, Phase 4's main risk, has no test

- **Severity**: ⚠️ WARNING
- **Impact**: 🔎 MEDIUM — real tradeoff; pause to reason through it
- **Dimension**: Blind Spots
- **Location**: Phase 4 §2; Critical Implementation Details ("One refresh at a time"); Testing Strategy
- **Detail**: The brief names parallel refreshes as Phase 4's main risk, and the plan prescribes a `SemaphoreSlim`. Only manual step 4.10 checks it, and S-01 can't trigger it: each role screen makes one protected call (`GET /api/me`), and `ApiStatusAlert` uses the plain client. Step 4.10 only exercises the refresh before a request is sent. Serialization, the 401 → refresh → retry path and "refresh failed → sign-out" never run before production. A bug would surface in S-02/S-04 as random sign-outs, which are hard to diagnose.
- **Fix A ⭐ Recommended**: A small `tests/ZgloszeniaWspolnoty.Client.Tests` (xUnit) project with three `BearerTokenHandler`/`AuthSession` tests on a stub `HttpMessageHandler` and a fake `IJSRuntime`: three parallel requests with an expired token → exactly one refresh; a 401 → one refresh and one retry, no loop; a failed refresh → session cleared and navigation to `/logowanie`.
  - Strength: Covers the risk the brief names, and runs in CI on every PR.
  - Tradeoff: A new project in the slnx, about 1 h of work.
  - Confidence: HIGH — these are plain C# classes, with no rendering.
  - Blind spot: Referencing the WASM project from a test project wasn't tried in this repo (it's standard with bUnit).
- **Fix B**: Defer it on purpose. State in Phase 4 that serialization can't be verified in S-01. Add a manual "failed refresh" step: log out through the `.http` file with the refresh token copied from the browser, then act in the app → `/logowanie`. Move the concurrency test to the first slice with parallel calls.
  - Strength: No extra work now.
  - Tradeoff: The hardest code ships without a serialization test.
  - Confidence: MED.
  - Blind spot: Which slice first makes parallel calls.
- **Decision**: FIXED (Fix B). Phase 4 §2 verification-limit note, a manual step and Progress row 4.13, a risk in the brief.

### F3 — A positional LoginRequest record breaks EditForm

- **Severity**: ⚠️ WARNING
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Plan Completeness
- **Location**: Phase 3 §1 (contract) ↔ Phase 4 §3 (`/logowanie`)
- **Detail**: `LoginRequest(Email, Password)` with `[Required]` and `[EmailAddress]` reads as a positional record, like the other DTOs. Phase 4 binds it in `EditForm` with `DataAnnotationsValidator`. All three variants fail (reproduced by the sub-agent): `@bind-Value` to an init-only property doesn't compile (CS8852); Blazor's validator doesn't see a parameter-targeted attribute (Email = null passes); MVC rejects `[property: Required]` on a record (500, `InvalidOperationException`). The Phase 3 contract would have to change in Phase 4.
- **Fix**: State in the contract that `LoginRequest` is a class with `{ get; set; }` properties and attributes on the properties (like today's `WeatherForecast`). The other DTOs can stay records.
- **Decision**: FIXED (Fix in plan). Phase 3 §1: `LoginRequest` is a class with settable properties.

### F4 — Phase 5: passwords in the conversation, incomplete secret procedures

- **Severity**: ⚠️ WARNING
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Blind Spots
- **Location**: Phase 5 §1–2; Phase 2 §4 (seeder logs)
- **Detail**:
  1. The plan suggests `! az containerapp secret set …` so the passwords never appear in the conversation. The `!` prefix runs the command in this session, so the whole line, password included, lands in the conversation.
  2. Retiring the `seed-password-N` secrets: env vars still reference them. Learn (manage-secrets) says to deploy a revision without the reference and deactivate the old revisions first, then delete the secret. The plan doesn't give this order.
  3. "Rotating the key invalidates every active session" is wrong. Refresh tokens don't depend on the key, so after a 401 the client silently refreshes. Rotation only invalidates access tokens.
  4. The API scales to zero (`runbook.md:103`), so the seeder runs at every cold start. If "exists → skip" logs the e-mail, residents' addresses land in Log Analytics every time.
- **Fix**: The user types the passwords in a separate terminal, without echo (e.g. `read -s PW`, then `--secrets seed-password-0="$PW"`). The runbook gets the retirement order (remove all `SeedAccounts__*` → new revision → remove the secrets, with approval) and a correct description of rotation. The seeder logs the entry index and role, not the e-mail.
- **Decision**: FIXED (Fix in plan). Phase 5 §1 (`read -s` in a separate terminal), Phase 5 §2 (rotation, retirement order), Phase 2 §4 (no e-mails in logs).

### F5 — Edge cases in refresh-token rotation

- **Severity**: 💡 OBSERVATION
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Blind Spots
- **Location**: Phase 3 §2 (Refresh); Phase 2 §2 (`RefreshToken`)
- **Detail**:
  1. Two simultaneous refreshes with the same valid token (e.g. after "Duplicate tab", which copies sessionStorage) both pass the "not revoked" check and issue two live tokens. The model has no concurrency token.
  2. A lost refresh response (weak signal on a phone) or a duplicated tab makes the next refresh look like reuse: the whole family is revoked and the user is signed out. The brief doesn't list this risk.
  3. Refresh rejects a locked-out account. Anyone who knows the manager's e-mail can end their active session with five wrong attempts (at the next refresh, within 15 min) and repeat it every 5 minutes. S-01 has no disabled accounts, so this check protects nothing.
- **Fix**: Make `RevokedAt` a concurrency token and treat a conflict as reuse. Drop the lockout check from Refresh (S-10 can add "account disabled"). Add point 2 to the brief's risks.
- **Decision**: FIXED (Fix in plan). Phase 2 §2 (`RevokedAt` concurrency token), Phase 3 §2 (no lockout check on refresh; a conflict counts as reuse), a risk in the brief.

### F6 — Weather/SignalR traces stay in the documentation

- **Severity**: 💡 OBSERVATION
- **Impact**: 🏃 LOW — quick decision; fix is obvious and narrowly scoped
- **Dimension**: Plan Completeness
- **Location**: Phase 1 §4; criterion 1.4
- **Detail**: Phase 1's contract misses these places:
  - `CLAUDE.md:5` (the project description with the Weather demo and SignalR);
  - `CLAUDE.md:10` (a commit example about weather);
  - `README.md:51` ("…przez HTTP (CORS) i SignalR");
  - `README.md:69` ("huby SignalR");
  - `context/deployment/runbook.md:101` (a tab with a SignalR WebSocket keeps a replica running);
  - `context/foundation/tech-stack.md:21` ("first use: WeatherHub").

  Criterion 1.4 searches only `src` and `tests`, so it won't catch them. Historical documents (`deploy-plan.md`, `infrastructure.md`, the baseline in `roadmap.md`) can stay.
- **Fix**: Add these places to Phase 1 §4 (runbook and tech-stack to the file list), and extend 1.4 with `git grep -n -i weather -- CLAUDE.md README.md context/deployment/runbook.md`.
- **Decision**: FIXED (Fix in plan). Phase 1 §4 contract and file list; a new criterion and Progress row 1.6 instead of changing 1.4, because Progress titles don't change after review.
