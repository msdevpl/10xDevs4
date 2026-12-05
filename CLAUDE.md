# Project Zgłoszenia Wspólnoty

## Project

"Zgłoszenia Wspólnoty": a web app where residents of a housing community report faults and the manager handles them (priority P1–P4, SLA deadline, status). Early MVP, deadline 2027-01-10. The solution is currently a Clean Architecture skeleton plus a demo *Weather* page with SignalR live updates. Business features are not built yet. Requirements live in context/foundation/prd.md, and stack decisions with their reasons in context/foundation/tech-stack.md. README and UI text are in Polish. Code, comments and commit messages are in English.

## Git workflow

- Never commit to or push `main`. Work on a feature branch, open a PR, and leave merging to the user.
- Commit messages: imperative, sentence case, no prefix (e.g. `Push live weather updates to the client via SignalR`). Put details in a bullet list in the body.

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
dotnet test ZgloszeniaWspolnoty.slnx --filter "FullyQualifiedName~WeatherHubTests"   # single class/test
dotnet format ZgloszeniaWspolnoty.slnx --verify-no-changes                           # style check against .editorconfig
```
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

- **Two separately deployed services.** The API (Azure Container Apps) and the Blazor WASM standalone client (Azure Static Web Apps) run on different origins. The client gets the API URL from `ApiBaseAddress` in `Client/wwwroot/appsettings*.json` and fails fast if it is missing. The API allows client origins through `Cors:AllowedOrigins`. The CORS policy calls `AllowCredentials()` because SignalR needs it. Don't reintroduce API-hosts-client: it was removed on purpose.
- **Dependency direction:** `Api → Application → Domain`, `Api → Infrastructure`, and `Client`, `Application`, `Api` → `Contracts`. `Domain` has no external dependencies. Domain rules (priority, SLA, duplicate detection) belong there.
- **Deliberately not used:** MediatR, full CQRS, and a generic repository over EF Core. Use EF Core directly from Infrastructure behind Application interfaces.
- **`Contracts`** holds the DTOs and SignalR client interfaces that both API and client use, so the two sides can't drift. A hub is `Hub<IXxxClient>`, and its route constant (e.g. `WeatherHubContract.Path`) lives next to the interface in Contracts. The Weather slice is the reference pattern: `Api/Weather/` (options + `ValidateOnStart`, singleton store, `BackgroundService` broadcasting through `IHubContext<THub, TClient>`) → `Contracts/IWeatherClient.cs` → `Client/Pages/Weather.razor`.
- **Health:** `GET /health` is the readiness probe. The client's `ApiStatusAlert` uses it. Register dependency checks (e.g. a DbContext check) in `Program.cs`.
- **UI:** MudBlazor (MIT) is the only component library for the client (decision 2026-12-04, reasons in tech-stack.md). Build new UI from MudBlazor components (`MudDataGrid` for lists, `MudForm`/`EditForm` with DataAnnotations, `MudDialog`, `MudChip` for P1–P4) instead of Bootstrap classes or hand-written CSS. Don't add Tailwind or a second component library. Keep the package version pinned in the Client csproj, and don't upgrade the major version before the MVP deadline.
- **AI provider:** production always uses Azure OpenAI in the EU (ticket descriptions may contain personal data). The provider is configuration behind `IChatClient` (`Ai:Provider` = `AzureOpenAI` | `OpenAICompatible`, plus `Ai:Endpoint`, `Ai:Model`, key in user-secrets). OpenRouter is allowed only in Development, with synthetic ticket descriptions, never real resident data. Don't add LiteLLM or another AI gateway in the MVP. Decision and reasons in tech-stack.md.
- **Deployed (2026-12-04):** API on Container Apps (polandcentral), client on Static Web Apps (eastus2), Azure SQL Basic provisioned in swedencentral (Entra-only; no code uses it yet), CI/CD with GitHub Actions and OIDC. See `context/deployment/deploy-plan.md`.
- **Planned, not implemented yet:** migrating the client from the template's Bootstrap to MudBlazor, EF Core + Azure SQL (local SQL Server via docker compose), ASP.NET Core Identity + custom JWT with refresh tokens, sent in the body/Authorization header (cross-origin, so no cookies), Azure OpenAI triage via `Microsoft.Extensions.AI`, and SendGrid P1 e-mail alerts.

## Tests

- xUnit. API integration tests use `WebApplicationFactory<Program>` in memory, so no running API is needed. Override config with `WithWebHostBuilder(b => b.UseSetting(...))`. Example: `RefreshIntervalSeconds=1` in `WeatherHubTests`.
- SignalR in tests: TestServer has no real sockets. Connect with `HttpMessageHandlerFactory = _ => server.CreateHandler()` and `HttpTransportType.LongPolling`.

<!-- BEGIN @przeprogramowani/10x-cli -->

## 10xDevs AI Toolkit - Module 2, Lesson 1

Move from sprint-zero setup to project orchestration with the **roadmap chain**:

```
(Module 1 foundation docs) -> /10x-roadmap -> backlog-ready roadmap items
```

`/10x-roadmap` is the lesson focus. `/10x-new` is intentionally introduced in Module 2, Lesson 2, when a selected roadmap item becomes an implementation change folder.

### Task Router - Where to start

| Skill | Use it when |
| --- | --- |
| **Roadmap (lesson focus)** | |
| `/10x-roadmap` | You have `context/foundation/prd.md` and a scaffolded project baseline, and you need a vertical-first MVP roadmap. The skill reads the PRD, inspects the code baseline, uses available foundation docs such as `tech-stack.md`, `infrastructure.md`, and `deploy-plan.md`, then writes `context/foundation/roadmap.md`. Use it BEFORE creating per-change folders or implementation plans. |
| **Re-run upstream if needed** | |
| `/10x-shape` / `/10x-prd` / `/10x-tech-stack-selector` / `/10x-bootstrapper` / `/10x-agents-md` / `/10x-infra-research` | Bundled from Module 1 so foundation contracts can be fixed before roadmap sequencing. If roadmap generation exposes a PRD gap, repair the PRD before pretending the backlog is ready. |

### How the chain hands off

- `/10x-roadmap` bridges product and implementation. It does not choose frameworks, design schemas, or write a per-change implementation plan.
- The output is `context/foundation/roadmap.md`: ordered milestones, vertical slices, bounded foundations, dependencies, unknowns, risk, and backlog handoff fields.
- Roadmap items should receive stable human-readable identifiers in backlog tools. The actual `context/changes/<change-id>/` folder is created in Lesson 2 with `/10x-new`.

### Roadmap boundaries

- Default to vertical slices: user-visible outcomes that cross UI, data, business logic, and integrations.
- Horizontal work is allowed only as a bounded enabler that names the downstream vertical milestone it unlocks.
- Avoid orphan horizontal work such as "build the whole database", "build all API endpoints", or "design the whole UI" before the first user-visible flow.
- Roadmap is not a calendar estimate. Do not invent dates, story points, or sprint velocity unless the user explicitly asks for a separate planning artifact.

### Foundation paths used by this lesson

- `context/foundation/prd.md` - input
- `context/foundation/tech-stack.md` - optional input
- `context/foundation/infrastructure.md` - optional input
- `context/deployment/deploy-plan.md` - optional input
- `context/foundation/roadmap.md` - output
- `context/foundation/lessons.md` - recurring rules and pitfalls
- `docs/reference/contract-surfaces.md` - load-bearing names registry

Skills must not write to `context/archive/`. Archived changes are immutable; if a resolved target path starts with `context/archive/`, abort with: "This change is archived. Open a new change with `/10x-new` instead."

<!-- END @przeprogramowani/10x-cli -->
