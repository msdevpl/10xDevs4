# Project Zgłoszenia Wspólnoty

## Project

"Zgłoszenia Wspólnoty": a web app where residents of a housing community report faults and the manager handles them (priority P1–P4, SLA deadline, status). Early MVP, deadline 2027-01-10. The solution is currently a Clean Architecture skeleton plus a demo *Weather* page with SignalR live updates. Business features are not built yet. Requirements live in context/foundation/prd.md, and stack decisions with their reasons in context/foundation/tech-stack.md. README and UI text are in Polish. Code, comments and commit messages are in English.

## Git workflow

- Never commit to or push `main`. Work on a feature branch, open a PR, and leave merging to the user.
- Commit messages: imperative, sentence case, no prefix (e.g. `Push live weather updates to the client via SignalR`). Put details in a bullet list in the body.

## Conventions and tripwires

- Secrets (JWT key, connection strings, SendGrid and Azure OpenAI keys) live in `dotnet user-secrets` locally and in Container Apps secrets in production, never in `appsettings*.json`.
- SignalR on more than one Container Apps replica needs sticky sessions or Azure SignalR Service. Each PR that sets `maxReplicas > 1` on the API's Container App must, in the same PR, enable session affinity on the ingress or switch to Azure SignalR Service.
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

A running API locks files in `bin/`. Stop it before building or testing from the same checkout.

## Architecture

- **Two separately deployed services.** The API (Azure Container Apps) and the Blazor WASM standalone client (Azure Static Web Apps) run on different origins. The client gets the API URL from `ApiBaseAddress` in `Client/wwwroot/appsettings*.json` and fails fast if it is missing. The API allows client origins through `Cors:AllowedOrigins`. The CORS policy calls `AllowCredentials()` because SignalR needs it. Don't reintroduce API-hosts-client: it was removed on purpose.
- **Dependency direction:** `Api → Application → Domain`, `Api → Infrastructure`, and `Client`, `Application`, `Api` → `Contracts`. `Domain` has no external dependencies. Domain rules (priority, SLA, duplicate detection) belong there.
- **Deliberately not used:** MediatR, full CQRS, and a generic repository over EF Core. Use EF Core directly from Infrastructure behind Application interfaces.
- **`Contracts`** holds the DTOs and SignalR client interfaces that both API and client use, so the two sides can't drift. A hub is `Hub<IXxxClient>`, and its route constant (e.g. `WeatherHubContract.Path`) lives next to the interface in Contracts. The Weather slice is the reference pattern: `Api/Weather/` (options + `ValidateOnStart`, singleton store, `BackgroundService` broadcasting through `IHubContext<THub, TClient>`) → `Contracts/IWeatherClient.cs` → `Client/Pages/Weather.razor`.
- **Health:** `GET /health` is the readiness probe. The client's `ApiStatusAlert` uses it. Register dependency checks (e.g. a DbContext check) in `Program.cs`.
- **Planned, not implemented yet:** EF Core + Azure SQL (local SQL Server via docker compose), ASP.NET Core Identity + custom JWT with refresh tokens, sent in the body/Authorization header (cross-origin, so no cookies), Azure OpenAI triage via `Microsoft.Extensions.AI`, and SendGrid P1 e-mail alerts.

## Tests

- xUnit. API integration tests use `WebApplicationFactory<Program>` in memory, so no running API is needed. Override config with `WithWebHostBuilder(b => b.UseSetting(...))`. Example: `RefreshIntervalSeconds=1` in `WeatherHubTests`.
- SignalR in tests: TestServer has no real sockets. Connect with `HttpMessageHandlerFactory = _ => server.CreateHandler()` and `HttpTransportType.LongPolling`.

