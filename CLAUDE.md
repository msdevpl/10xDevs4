# Project Zgłoszenia Wspólnoty

## Project

"Zgłoszenia Wspólnoty": a web app where residents of a housing community report faults and the manager handles them (priority P1–P4, SLA deadline, status). Early MVP, deadline 2027-01-10. The solution is currently a deployed Clean Architecture skeleton (API, client, Azure SQL). Business features are not built yet. Requirements live in context/foundation/prd.md, and stack decisions with their reasons in context/foundation/tech-stack.md. README and UI text are in Polish. Code, comments and commit messages are in English.

## Git workflow

- Never commit to or push `main`. Work on a feature branch, open a PR, and leave merging to the user.
- Commit messages: imperative, sentence case, no prefix (e.g. `Check the database in the health endpoint`). Put details in a bullet list in the body.

## Conventions and tripwires

- Secrets (JWT key, connection strings, SendGrid and Azure OpenAI keys) live in `dotnet user-secrets` locally and in Container Apps secrets in production, never in `appsettings*.json`.
- SignalR on more than one Container Apps replica needs sticky sessions or Azure SignalR Service. Each PR that sets `maxReplicas > 1` on the API's Container App must, in the same PR, enable session affinity on the ingress or switch to Azure SignalR Service.
- Production deploys only through `deploy.yml` on `main`, with OIDC. Don't create client secrets or long-lived tokens for Azure, and never run `az` changes against `rg-zgloszenia-mvp` that alter shape (replicas, ingress, SKU), RBAC or identities, or delete resources, without the user's approval. Keep EF migrations additive, because a rollback runs old code on the new schema.
- `context/` is project documentation managed by the 10x skills. `context/archive/` is immutable.

## Commands

.NET 10 SDK, pinned in `global.json`. Solution file: `ZgloszeniaWspolnoty.slnx`.

```bash
dotnet build ZgloszeniaWspolnoty.slnx
dotnet test ZgloszeniaWspolnoty.slnx
dotnet test tests/ZgloszeniaWspolnoty.Api.IntegrationTests
dotnet test ZgloszeniaWspolnoty.slnx --filter "FullyQualifiedName~AuthEndpointsTests"     # single class/test
dotnet format ZgloszeniaWspolnoty.slnx --verify-no-changes                           # style check against .editorconfig
```

EF Core migrations (dotnet-ef pinned in `.config/dotnet-tools.json`; local SQL Server via `docker compose up -d`, setup in README.md):

```bash
dotnet tool restore
dotnet ef migrations add <Name> --project src/ZgloszeniaWspolnoty.Infrastructure --startup-project src/ZgloszeniaWspolnoty.Api --output-dir Persistence/Migrations
dotnet ef database update --project src/ZgloszeniaWspolnoty.Infrastructure --startup-project src/ZgloszeniaWspolnoty.Api
dotnet ef migrations has-pending-model-changes --project src/ZgloszeniaWspolnoty.Infrastructure --startup-project src/ZgloszeniaWspolnoty.Api   # CI fails if the model changed without a migration
```
Production migrations run only in the `migrate` job of `deploy.yml` (an EF bundle, as the CI identity); never apply them to Azure SQL by hand.
Running locally (API and client in two terminals, ports): see README.md, section "Uruchomienie".

Deploy and operate (Azure; names in `infra/azure/env.sh`, details in `context/deployment/runbook.md`):

```bash
source infra/azure/env.sh                                                # in zsh write ${VAR} before a colon
gh workflow run deploy.yml --ref main                                    # manual deploy; a merge to main deploys by itself
gh run watch <id> --exit-status                                          # follow a run (gh run view <id> --log-failed)
az containerapp update -n $APP -g $RG --image ${IMAGE}:<previous-sha>    # roll the API back (tags are commit SHAs, never latest)
az containerapp logs show -n $APP -g $RG --tail 50 --format text        # app logs (--type system needs --format json)
az containerapp revision list -n $APP -g $RG -o table                   # revision health
```

A running API locks files in `bin/`. Stop it before building or testing from the same checkout.

## Architecture

- **Two separately deployed services.** The API (Azure Container Apps) and the Blazor WASM standalone client (Azure Static Web Apps) run on different origins. The client gets the API URL from `ApiBaseAddress` in `Client/wwwroot/appsettings*.json` and fails fast if it is missing. The API allows client origins through `Cors:AllowedOrigins`. The CORS policy calls `AllowCredentials()` because the planned SignalR hubs need it. Don't reintroduce API-hosts-client: it was removed on purpose.
- **Dependency direction:** `Api → Application → Domain`, `Api → Infrastructure`, and `Client`, `Application`, `Api` → `Contracts`. `Domain` has no external dependencies. Domain rules (priority, SLA, duplicate detection) belong there.
- **Deliberately not used:** MediatR, full CQRS, and a generic repository over EF Core. Use EF Core directly from Infrastructure behind Application interfaces.
- **Accounts module (decision 2026-12-06):** sign-in, account management and password reset are one module of the API, not a separate service: `Contracts/Auth`+`Users`, `Application/Auth`+`Users`, `Infrastructure/Identity`, `/api/auth/*`, `/api/me`, `/api/users/*`, tables in SQL schema `identity` (set per entity with `ToTable`, never `HasDefaultSchema`; `IDENTITY` is a T-SQL reserved word, so raw SQL must write `[identity].AspNetUsers`). Other modules store a user as a plain `Guid`, read user data only through an Application interface of the module (e.g. `IUserDirectory`), never touch `UserManager`/`AppUser` or join Identity tables, and use `ON DELETE NO ACTION` for any FK to `identity.AspNetUsers`. Reasons in tech-stack.md (`accounts_module`).
- **`Contracts`** holds the DTOs and SignalR client interfaces that both API and client use, so the two sides can't drift. A hub is `Hub<IXxxClient>`, and its route constant (e.g. `XxxHubContract.Path`) lives next to the interface in Contracts. Server code pushes to clients through `IHubContext<THub, TClient>`.
- **Authentication (S-01):** ASP.NET Core Identity (`AddIdentityCore`, no cookies) plus self-issued HS256 JWTs: `AuthService`/`TokenService` in `Infrastructure/Identity` behind `IAuthService` (Application). Access token 15 min with claims `sub`, `email`, `name`, `role`, `jti` (names in `Contracts/Auth/AuthClaimTypes`; JwtBearer keeps them with `MapInboundClaims = false`). Refresh token 12 h, single-use, rotated within a family; the database stores only its SHA-256 hash, and reusing a revoked token revokes the whole family. Tokens travel in the body and the `Authorization` header (cross-origin, so no cookies). `JwtOptions` (section `Jwt`) is validated on start: `Jwt:SigningKey` lives only in user-secrets / the Container Apps secret. A **fallback policy requires an authenticated user on every endpoint**, so new endpoints are protected by default; anonymous ones need an explicit `[AllowAnonymous]` (today only login, refresh, logout, `/health` and OpenAPI). Roles (`Resident`, `Staff`, `Manager`) are constants in `Contracts/Auth/AppRoles`, one role per account; startup accounts come from the `SeedAccounts` configuration array (`AccountSeeder`, creates missing accounts, never changes existing ones). Time comes from `TimeProvider`, so tests can move the clock.
- **Health:** `GET /health` is the readiness probe (anonymous). The client's `ApiStatusAlert` uses it. Register dependency checks (e.g. a DbContext check) in `Program.cs`.
- **UI:** MudBlazor (MIT) is the only component library for the client (decision 2026-12-04, reasons in tech-stack.md). Build new UI from MudBlazor components (`MudDataGrid` for lists, `MudForm`/`EditForm` with DataAnnotations, `MudDialog`, `MudChip` for P1–P4) instead of Bootstrap classes or hand-written CSS. Don't add Tailwind or a second component library. Keep the package version pinned in the Client csproj, and don't upgrade the major version before the MVP deadline.
- **AI provider:** production always uses Azure OpenAI in the EU (ticket descriptions may contain personal data). The provider is configuration behind `IChatClient` (`Ai:Provider` = `AzureOpenAI` | `OpenAICompatible`, plus `Ai:Endpoint`, `Ai:Model`, key in user-secrets). OpenRouter is allowed only in Development, with synthetic ticket descriptions, never real resident data. Don't add LiteLLM or another AI gateway in the MVP. Decision and reasons in tech-stack.md.
- **Deployed (2026-12-04):** API on Container Apps (polandcentral), client on Static Web Apps (eastus2), Azure SQL Basic in swedencentral (Entra-only, the API connects with its managed identity), CI/CD with GitHub Actions and OIDC. See `context/deployment/deploy-plan.md`.
- **EF Core + Azure SQL (2026-12-06):** `AppDbContext` in `Infrastructure/Persistence`, `/health` checks the database, local SQL Server via docker compose, and migrations applied in production by the `migrate` job in `deploy.yml` before `deploy-api`. Details in `context/deployment/runbook.md` (Migrations).
- **Client sign-in (S-01):** the session (tokens and `CurrentUserDto`) lives in sessionStorage (`Client/Auth/SessionStore`), so it survives F5 and ends with the tab. `AuthSession` (singleton, because `IHttpClientFactory` builds handlers in their own DI scope) signs in and out and refreshes one at a time behind a `SemaphoreSlim`: a reused refresh token revokes the whole family. `BearerTokenHandler` on the named client `"Api"` attaches the token, refreshes it 30 s before expiry, retries a 401 once after a refresh, and sends the user to `/logowanie` when the refresh is rejected. **Protected API calls go through the `"Api"` client** (`ApiHttpClients.Authenticated` via `IHttpClientFactory`); the plain `ApiHttpClients.Anonymous` client is only for `/health` and `/api/auth/*`. Role screens use `[Authorize(Roles = AppRoles.X)]`; routes and each role's landing screen are in `Client/Auth/AppPaths`.
- **Planned, not implemented yet:** Azure OpenAI triage via `Microsoft.Extensions.AI`, and SendGrid P1 e-mail alerts.

## Tests

- xUnit. API integration tests use `WebApplicationFactory<Program>` in memory, so no running API is needed. Override config with `WithWebHostBuilder(b => b.UseSetting(...))`. Example: `ConnectionStrings:Default` in `HealthEndpointTests`. `ApiFactory` sets a fake `Jwt:SigningKey` (without one no host starts), so build test hosts from it. Create accounts with `TestUsers.CreateAsync` (unique e-mail: all tests share one database), and move the clock with `FakeTimeProvider` registered through `ConfigureTestServices`.
- SignalR in tests, when a hub returns: TestServer has no real sockets. Connect with `HttpMessageHandlerFactory = _ => server.CreateHandler()` and `HttpTransportType.LongPolling`.

<!-- BEGIN @przeprogramowani/10x-cli -->

## 10xDevs AI Toolkit - Module 2, Lesson 3

Review AI-generated code before merge with the **implementation review chain**:

```
/10x-implement -> /10x-impl-review -> triage -> (/10x-lesson | fix | skip | disagree)
```

`/10x-impl-review` is the lesson focus. Review is a quality gate, not an instruction to fix every finding.

### Task Router - Where to start

| Skill | Use it when |
| --- | --- |
| **Code review (lesson focus)** | |
| `/10x-impl-review <change-id>` | You have implemented code and want a structured review before merge. The skill checks plan adherence, scope discipline, safety and quality, architecture, pattern consistency, and success criteria, then presents findings for triage. |
| **Recurring lesson outcome** | |
| `/10x-lesson` | A finding reveals a recurring project rule or agent failure pattern. Record it in `context/foundation/lessons.md` instead of treating it as a one-off note. |

### Triage discipline

- Severity says how bad the finding is. Impact says how much the decision matters now.
- Valid outcomes: fix now, fix differently, skip, accept as risk, record as recurring rule (`/10x-lesson`), disagree.
- Fix critical findings. Do not burn hours on low-impact observations just because the agent found them.
- Conscious skipping of low-impact findings is a valid review outcome, not negligence.
- If you disagree with a finding, record why. Wrong agent reasoning is also signal.

### Review boundaries

- This lesson reviews implemented code. It does not create the plan, execute new phases, or teach CI review.
- Testing strategy and quality gates are introduced in Module 3.
- Do not use `/10x-contract` as a triage outcome in this lesson.

### Paths used by this lesson

- `context/changes/<change-id>/plan.md` - expected implementation contract
- `context/changes/<change-id>/reviews/` - review output
- `context/foundation/lessons.md` - recurring lessons

Skills must not write to `context/archive/`. Archived changes are immutable; if a resolved target path starts with `context/archive/`, abort with: "This change is archived. Open a new change with `/10x-new` instead."

<!-- END @przeprogramowani/10x-cli -->
