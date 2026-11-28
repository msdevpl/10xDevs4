---
bootstrapped_at: 2026-11-28T14:11:51Z
starter_id: custom
starter_name: ASP.NET Core Web API + Blazor WebAssembly (standalone) + Shared
project_name: zgloszenia-wspolnoty
language_family: dotnet
package_manager: dotnet
cwd_strategy: subdir-then-move
bootstrapper_confidence: best-effort
phase_3_status: ok
audit_command: dotnet list package --vulnerable --include-transitive
---

# Bootstrap verification — zgloszenia-wspolnoty

## Hand-off

Source: `context/foundation/tech-stack.md` (verbatim).

```yaml
starter_id: custom
custom_starter:
  name: ASP.NET Core Web API + Blazor WebAssembly (standalone) + Shared
  docs_url: https://learn.microsoft.com/aspnet/core/blazor/security/webassembly/standalone-with-identity
package_manager: dotnet
project_name: zgloszenia-wspolnoty
hints:
  language_family: dotnet
  team_size: solo
  solution_layout: "Clean Architecture: Domain (entities, domain rules e.g. ticket prioritization & deduplication; no dependencies) + Application (use-case services, interfaces, DTO mapping) + Infrastructure (EF Core DbContext/migrations, Identity, JWT TokenService, implements Application interfaces) + Api (ASP.NET Core Web API, thin controllers, composition root) + Client (Blazor WASM standalone) + Shared (API contract DTOs, validation) + tests (Domain.Tests unit, Api.IntegrationTests via WebApplicationFactory)"
  architecture: "pragmatic Clean Architecture; dependencies point inward only (Api -> Application -> Domain; Infrastructure -> Application); NO MediatR, NO full CQRS/event sourcing, NO generic repository over EF Core (DbContext is the unit of work, exposed via an Application-level interface) unless a concrete need appears"
  engineering_conventions: "SOLID; constructor DI; async end-to-end with CancellationToken; <Nullable>enable</Nullable>, <TreatWarningsAsErrors>true</TreatWarningsAsErrors>, .NET analyzers via Directory.Build.props; validation at API boundary; global exception handling returning ProblemDetails; structured logging via ILogger; options pattern for config; secrets never in repo (user-secrets locally, env vars/Container Apps secrets in prod); unit tests for domain rules, integration tests for API + auth"
  frontend: blazor-wasm-standalone
  auth_strategy: "ASP.NET Core Identity user store + self-issued JWT access token (~15 min, role claims) + rotating refresh token persisted in DB; registration disabled; no external IdP"
  database: "Azure SQL Database (EF Core + Microsoft.EntityFrameworkCore.SqlServer); prod: Azure SQL Basic (DTU, ~5 USD/mo, no auto-pause); local: SQL Server 2022 container via docker compose (Rosetta on Apple Silicon)"
  deployment_target: azure-container-apps
  containerization: "single image (Api serves Blazor WASM static files); Dockerfile in repo; image pushed to GHCR from GitHub Actions; DB never containerized in prod"
  local_dev: "docker compose for SQL Server; app run via dotnet watch"
  email_notifications: "FR-023 only (P1 alert e-mail to manager on ticket creation); Twilio SendGrid via official SendGrid C# library (https://github.com/sendgrid/sendgrid-csharp) behind an Application-level interface (e.g. IP1AlertNotifier / IEmailSender) implemented in Infrastructure; sent in-process right after the ticket is saved (no background job framework in MVP), failure logged via ILogger and persisted on the ticket (alert sent / failed), never rolls back the ticket; recipient address(es), sender and API key via options pattern + user-secrets/Container Apps secrets; sender domain verified in SendGrid (SPF/DKIM); integration tests use a fake sender (no real e-mails in CI)"
  ai_integration: "FR-022 only (AI triage suggestion for manager on 'Do oceny' tickets); Azure OpenAI deployment in an EU region (built-in content filters + Prompt Shields act as input/output guardrails; no custom gateway, no LiteLLM in MVP); Microsoft.Extensions.AI IChatClient registered via DI behind an Application-level interface (e.g. ITriageSuggestionService) implemented in Infrastructure; structured JSON output validated against the category list and P1-P4 (invalid -> rejected); send ticket description only (no reporter identity, no location field); on-demand call from API endpoint (no background job), HttpClient timeout ~10 s, failure -> 'suggestion unavailable'; log model, latency, tokens, accepted/ignored via ILogger; persist suggestion + accepted flag; endpoint/key/deployment via options pattern + user-secrets/Container Apps secrets; integration tests use a fake IChatClient (no real model calls in CI); Langfuse (cloud, via OpenTelemetry) optional post-MVP"
  cross_platform_dev: "developer alternates between macOS (Apple Silicon) and Windows; bootstrapper must generate: global.json pinning the .NET SDK version (rollForward: latestFeature); .gitattributes with '* text=auto eol=lf' (plus *.sh eol=lf, binaries marked binary); .editorconfig (LF, indentation, C# style rules shared by both machines); same docker compose SQL Server container on both OSes (no LocalDB, identical connection string); file/path names treated as case-sensitive (prod is Linux container) and paths built with Path.Combine, never hard-coded separators; README 'per-machine setup' section listing: dotnet dev-certs https --trust, required user-secrets keys (JWT signing key, DB connection string), Docker Desktop; IDE: JetBrains Rider on both (or VS 2022 on Windows + VS Code C# Dev Kit on macOS); sync only via git, repo never inside iCloud/OneDrive/Dropbox folders"
  deployment_priority: "early-skeleton: public deploy is MVP scope; first Azure deploy right after the first working feature (login + ticket list), then auto-deploy on every merge"
  ci_provider: github-actions
  ci_default_flow: auto-deploy-on-merge
  bootstrapper_confidence: best-effort
  path_taken: custom
  quality_override: false
  self_check_answers:
    typed: true
    from_official_starter: true
    conventions: true
    docs_current: true
    can_judge_agent: true
  has_auth: true
  has_payments: false
  has_realtime: false
  has_ai: true
  has_background_jobs: false
```

### Why this stack

A solo developer with years of .NET Framework 4.8 and older (MVC 5 era) experience, no React knowledge and a hard deadline of 2027-01-10 (3-week after-hours MVP), wants a separate API and frontend with self-implemented JWT authentication and authorization. Delivering on time matters most. The pick is an ASP.NET Core Web API backend plus a standalone Blazor WebAssembly client, with a Shared project for DTOs and DataAnnotations validation. Everything is C#, so the user can judge agent output, and the API contract cannot drift between client and server. This beats React+Vite, which would mean learning a new language and framework under deadline, and the Blazor Web App render-mode model, which is newer and easily mixed up by agents. Identity stores users and the three roles, with self-registration disabled because administration creates accounts. The API issues short-lived JWT access tokens carrying role claims, plus rotating refresh tokens stored in Azure SQL via EF Core (SQL Server provider, familiar to the user from .NET Framework work and the default, best-supported EF Core/Identity provider). Endpoints are protected with `AddJwtBearer` and role/policy `[Authorize]`, and no external IdP is used, to protect the timeline. The agent implements auth (TokenService, login/refresh/logout endpoints, role policies, client AuthenticationStateProvider + token DelegatingHandler) with integration tests, and the user reviews it; budget roughly 1–2 evenings against the PRD's FR scope. The API also serves the WASM static files, so there is a single container image, one origin and no CORS. GitHub Actions builds the image, pushes it to GHCR and deploys to Azure Container Apps on merge (scale-to-zero keeps cost low at this traffic). Production data lives in Azure SQL Database Basic (~5 USD/month, no serverless auto-pause, managed backups), never in a container. Locally, SQL Server 2022 runs via docker compose and the app via `dotnet watch`. One small AI feature is in scope (FR-022): an on-demand triage suggestion for the manager on unclassified tickets. It calls Azure OpenAI (EU region) through `Microsoft.Extensions.AI`, sends only the ticket description, returns validated structured output and only ever advises (the manager applies it via the audited priority correction). Its failure never blocks the app. A P1 ticket immediately e-mails the manager via SendGrid (FR-023), so an emergency reported at night is not left unseen. Development alternates between macOS and Windows. The repo therefore pins the SDK (`global.json`) and normalizes line endings and style (`.gitattributes`, `.editorconfig`). File names are treated as case-sensitive to match the Linux production container, and per-machine setup (dev certs, user-secrets) is documented in the README. The app must be publicly reachable by the deadline, so deployment is MVP scope: the first deploy happens right after the first working feature (walking skeleton), not at the end. The solution follows a pragmatic Clean Architecture (Domain / Application / Infrastructure / Api, plus Client and Shared) with dependencies pointing inward. The PRD's real domain rules (prioritization, deduplication) get a dependency-free, unit-testable home. Ceremony like MediatR, full CQRS or a generic repository over EF Core is deliberately left out to protect the deadline. Engineering conventions (SOLID, nullable + warnings-as-errors, ProblemDetails, options pattern, no secrets in repo) are binding. The generated CLAUDE.md should carry the layer dependency rules, these conventions, .NET Framework→Core migration notes (Program.cs/DI/middleware/appsettings, no System.Web), Blazor WASM component conventions and the JWT/refresh-token flow.

## Pre-scaffold verification

| Signal      | Value   | Severity | Notes |
| ----------- | ------- | -------- | ----- |
| npm package | not run | —        | Non-JS starter (`language_family: dotnet`); no npm CLI involved. |
| GitHub repo | not run | —        | `custom_starter.docs_url` is learn.microsoft.com, not GitHub — no recency signal available. Templates ship inside the .NET SDK itself. |
| .NET SDK    | 10.0.404 (also 11.0.100 installed) | fresh | Installed this session via Homebrew (`dotnet-sdk@10`, `dotnet-sdk`). Pre-existing SDKs 6.0.425 / 7.0.317 are out of support. `dotnet` was not on PATH; lives at `/usr/local/share/dotnet/dotnet`. |

## Scaffold log

**Resolved invocation** (custom starter, chained official `dotnet new` templates; approved by the user before running; docs: https://learn.microsoft.com/dotnet/core/tools/dotnet-new):

```bash
N=ZgloszeniaWspolnoty
mkdir -p .bootstrap-scaffold && cd .bootstrap-scaffold
dotnet new globaljson --sdk-version 10.0.404 --roll-forward latestFeature
dotnet new gitignore
dotnet new editorconfig
dotnet new sln -n "$N"
dotnet new classlib   -f net10.0 -o "src/$N.Domain"         -n "$N.Domain"
dotnet new classlib   -f net10.0 -o "src/$N.Application"    -n "$N.Application"
dotnet new classlib   -f net10.0 -o "src/$N.Infrastructure" -n "$N.Infrastructure"
dotnet new classlib   -f net10.0 -o "src/$N.Shared"         -n "$N.Shared"
dotnet new webapi     -f net10.0 -o "src/$N.Api"            -n "$N.Api" --use-controllers
dotnet new blazorwasm -f net10.0 -o "src/$N.Client"         -n "$N.Client"
dotnet new xunit      -f net10.0 -o "tests/$N.Domain.Tests"         -n "$N.Domain.Tests"
dotnet new xunit      -f net10.0 -o "tests/$N.Api.IntegrationTests" -n "$N.Api.IntegrationTests"
dotnet sln "$N.slnx" add src/*/*.csproj tests/*/*.csproj
dotnet add "src/$N.Application"    reference "src/$N.Domain" "src/$N.Shared"
dotnet add "src/$N.Infrastructure" reference "src/$N.Application"
dotnet add "src/$N.Api"            reference "src/$N.Application" "src/$N.Infrastructure" "src/$N.Shared" "src/$N.Client"
dotnet add "src/$N.Client"         reference "src/$N.Shared"
dotnet add "tests/$N.Domain.Tests"         reference "src/$N.Domain"
dotnet add "tests/$N.Api.IntegrationTests" reference "src/$N.Api"
dotnet build "$N.slnx"
```

**Strategy**: subdir-then-move
**Exit code**: 0 (`dotnet build`: 0 warnings, 0 errors)
**Files moved**: 86 (`bin/` and `obj/` build output deleted before move-up — it held absolute paths into `.bootstrap-scaffold/`)
**Conflicts (.scaffold siblings)**: none
**context/ entries dropped**: none
**.gitignore handling**: absent in cwd — moved silently (`dotnet new gitignore` template)
**.bootstrap-scaffold cleanup**: deleted

Resulting layout:

```
ZgloszeniaWspolnoty.slnx  global.json  .editorconfig  .gitignore
src/  ZgloszeniaWspolnoty.{Domain,Application,Infrastructure,Shared,Api,Client}
tests/ ZgloszeniaWspolnoty.{Domain.Tests,Api.IntegrationTests}
```

Template sample code still present (to delete during implementation): `WeatherForecast.cs`, `WeatherForecastController.cs`, `Class1.cs` ×4, `UnitTest1.cs` ×2, Client `Counter.razor` / `Weather.razor` / `sample-data/weather.json`.

## Post-scaffold audit

**Tool**: `dotnet list package --vulnerable --include-transitive` (after `dotnet restore`, source: nuget.org)
**Exit code**: 0
**Summary**: 0 CRITICAL, 0 HIGH, 0 MODERATE, 0 LOW
**Direct vs transitive**: 0/0/0/0 direct of total 0/0/0/0 (transitive included in scan)

All 8 projects reported no vulnerable packages against the current sources.

#### CRITICAL findings

None.

#### HIGH findings

None.

#### MODERATE findings

None.

#### LOW / INFO findings

None.

## Hints recorded but not acted on

| Hint                     | Value |
| ------------------------ | ----- |
| bootstrapper_confidence  | best-effort |
| quality_override         | false |
| path_taken               | custom |
| self_check_answers       | typed: true, from_official_starter: true, conventions: true, docs_current: true, can_judge_agent: true |
| team_size                | solo |
| deployment_target        | azure-container-apps |
| ci_provider              | github-actions |
| ci_default_flow          | auto-deploy-on-merge |
| deployment_priority      | early-skeleton |
| has_auth                 | true |
| has_payments             | false |
| has_realtime             | false |
| has_ai                   | true |
| has_background_jobs      | false |
| solution_layout          | Acted on structurally (projects + references). Layer contents not generated. |
| architecture / engineering_conventions | Not acted on: no `Directory.Build.props` (Nullable, TreatWarningsAsErrors, analyzers), no ProblemDetails/exception handling. |
| auth_strategy            | Not acted on: no Identity / JWT / refresh-token packages or code. |
| database / local_dev     | Not acted on: no EF Core packages, no `docker-compose.yml` for SQL Server. |
| containerization         | Not acted on: no Dockerfile; Api does not yet serve the WASM client (needs `Microsoft.AspNetCore.Components.WebAssembly.Server` + `UseBlazorFrameworkFiles`). |
| email_notifications / ai_integration | Not acted on: no SendGrid / Microsoft.Extensions.AI packages. |
| cross_platform_dev       | Partially acted on: `global.json` (10.0.404, `latestFeature`) and `.editorconfig` generated. Not generated: `.gitattributes` (`* text=auto eol=lf`), README per-machine setup section. |

## Next steps

Next: a future skill will set up agent context (CLAUDE.md, AGENTS.md). For now, your project is scaffolded and verified — happy hacking.

Useful manual steps in the meantime:
- `git init` (if you have not already) to start your own repo history. (This repo already has git history — commit the scaffold.)
- Review any `.scaffold` siblings the conflict policy created and decide which version of each file to keep. (None created this run.)
- Address audit findings per your project's risk tolerance — the full breakdown is in this log. (Clean tree.)
- Ensure `dotnet` is on PATH (`/usr/local/share/dotnet`) in every shell, on both macOS and Windows machines.
