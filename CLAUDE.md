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

## 10xDevs AI Toolkit — Module 1, Lesson 5

Pick a deployment platform and ship to production with the **infra chain**:

```
(/10x-init  →  /10x-shape  →  /10x-prd  →  /10x-tech-stack-selector  →  /10x-bootstrapper  →  /10x-agents-md  →  /10x-rule-review  →  /10x-lesson)  →  /10x-infra-research  →  Plan Mode deploy
```

The full Module 1 chain ships from Lessons 1–4 (re-included so you can fix any earlier contract mid-flight). `/10x-infra-research` is the lesson's main topic; the deploy step itself uses the host's built-in **Plan Mode** rather than a dedicated skill — the artifact (`context/deployment/deploy-plan.md`) is what carries forward.

### Task Router — Where to start

| Skill | Use it when |
| --- | --- |
| **Infrastructure (lesson focus)** | |
| `/10x-infra-research [path-to-tech-stack-or-prd]` | You have a `context/foundation/tech-stack.md` (and ideally a `prd.md`) and need to pick an MVP deployment platform. The skill loads the stack as a hard constraint, runs a 5-question developer interview (persistent connections, cost sensitivity, existing familiarity, global reach, co-location preference), spawns parallel subagent research across six candidate platforms, scores them Pass/Partial/Fail across the five agent-friendly criteria from `references/agent-friendly-criteria.md`, shortlists the top three, and runs a three-lens anti-bias cross-check on the leader (devil's advocate, pre-mortem, unknown unknowns) before writing `context/foundation/infrastructure.md`. Use AFTER `/10x-tech-stack-selector`, BEFORE `/10x-implement`. |
| **Deploy (host built-in, not a skill)** | |
| Plan Mode deploy | You have `infrastructure.md` + `tech-stack.md` and want a read-only plan reviewed before any mutation hits the platform. Activate the host's plan mode (Claude Code: `Shift+Tab` cycles default → auto-accept → plan; IDE: dedicated button) with the prompt "Wykonajmy pierwsze wdrożenie w oparciu o `@infrastructure.md`, zgodnie ze stackiem z `@tech-stack.md`". Read the plan, demand corrections, approve, then let the agent execute. The approved plan persists at `context/deployment/deploy-plan.md` so the next lesson's milestone planning can reference what's already deployed and which secrets are already wired. |
| **Re-run upstream if needed** | |
| `/10x-init` / `/10x-shape` / `/10x-prd` / `/10x-tech-stack-selector` / `/10x-bootstrapper` / `/10x-agents-md` / `/10x-rule-review` / `/10x-lesson` / `/10x-stack-assess` / `/10x-health-check` | Bundled so you can patch any earlier contract mid-flight. If the anti-bias cross-check forces a platform swap that pushes a stack-shaped decision (e.g. "this DB doesn't fit any platform we'd accept"), re-run `/10x-tech-stack-selector` to keep `tech-stack.md` and `infrastructure.md` aligned. |

### How the chain hands off

- `/10x-infra-research` reads `context/foundation/tech-stack.md` (language, framework, runtime, database) as **hard constraints** — platforms that can't run the stack are dropped before scoring. It also reads `context/foundation/prd.md` (scale, latency, uptime expectations) as **soft weights** when scoring. Both inputs are optional but strongly recommended; without them the skill proceeds but warns.
- The skill writes `context/foundation/infrastructure.md` as the third foundation contract: frontmatter (`project`, `researched_at`, `recommended_platform`, `runner_up`, `context_type`, `tech_stack`) plus a body covering recommendation, full platform comparison with scoring matrix, anti-bias findings, operational story (preview / secrets / rollback / approval / logs), and a risk register tying every entry back to the lens that surfaced it. On collision the skill prompts: overwrite, save as `infrastructure-v2.md`, or abort.
- Plan Mode reads `infrastructure.md` and `tech-stack.md` together. The agent emits a step-by-step plan covering automated steps it owns, manual setup gates (account creation, secret configuration), exact deploy commands (Pages vs Workers commands are NOT interchangeable on Cloudflare — the plan must specify), and verification steps. The plan is rejected/edited until it's right; only then does Plan Mode exit and execution begin. The approved plan lands at `context/deployment/deploy-plan.md` and is consumed downstream by milestone-planning skills as ground truth for "what's already deployed".

### What the lesson's skills capture (and what they do NOT)

- **`/10x-infra-research` captures**: platform shortlist scored against five agent-friendly criteria (CLI quality, managed/serverless degree, agent-readable docs, stable/scriptable deploy API, MCP or first-class agent integration), three anti-bias outputs on the leader (numbered weaknesses, 150–200-word failure narrative, 3–5 unknown-unknowns), an operational story with one concrete answer per axis (not categories), and a risk register where every row names its source lens (`Devil's advocate` / `Pre-mortem` / `Unknown unknowns` / `Research finding`). Status of every non-GA feature is captured inline (`beta` / `preview` / `region-limited` / `deprecated`) with the date the status was checked.
- **`/10x-infra-research` does NOT** build Docker images or write Dockerfiles, configure CI/CD pipelines, or plan beyond MVP scope (multi-region HA is explicitly out of scope). It does NOT decide for you — the user accepts, swaps to runner-up, or aborts after the cross-check, and that decision is recorded in the output.
- **Plan Mode** captures: an explicit human gate between "agent has a plan" and "agent mutates production". The artifact (`deploy-plan.md`) is the audit trail for "what was supposed to happen" when the live run goes sideways. Plan Mode does NOT replace `/10x-infra-research` (the platform decision must already be made — Plan Mode plans the deploy, it doesn't pick where to deploy).

### The five agent-friendly criteria (and why they're load-bearing)

The criteria that make `/10x-infra-research`'s scoring matrix are not generic "good platform" axes — they're the specific traits that determine whether an agent can operate this platform from a session without you holding its hand:

1. **CLI-first** — every routine operation has a documented command; the agent doesn't need to click in a panel.
2. **Managed / serverless** — fewer moving pieces means fewer ways the agent (or you) breaks something the platform was supposed to handle.
3. **Agent-readable docs** — markdown / `llms.txt` / GitHub-hosted docs the agent can fetch and parse, not JS-rendered marketing pages.
4. **Stable, scriptable deploy API** — predictable exit codes, structured output, no interactive prompts mid-deploy.
5. **MCP server or first-class agent integration** — bonus, not required. CLI alone is fine for MVP; MCP earns its keep when the agent makes dozens of structured queries against live state.

Hard filters apply before scoring (persistent-connection requirement drops Netlify/Vercel serverless-only; tech-stack runtime mismatch drops the platform entirely). Interview answers reweight criteria after — cost sensitivity penalizes expensive base tiers, familiarity breaks ties, global-reach preference favours edge-native platforms, co-location preference favours integrated databases.

### Anti-bias as a decision discipline (not theatre)

Every research conversation with an LLM has a built-in tilt toward whatever the user already signalled. `/10x-infra-research` runs three structured lenses against the leader BEFORE the file is written, not after:

- **Devil's advocate** — *find the weaknesses, hidden costs, and failure modes specific to deploying `<this stack>` on `<this platform>`*. Output is a numbered list of 3–5 specifics, not categories.
- **Pre-mortem** — *six months later, this decision turned out to be a complete disaster; walk through the assumptions and underestimated risks that led there*. Output is a 150–200-word narrative; narratives surface concrete failure shapes that abstract risk lists hide.
- **Unknown unknowns** — *what's true about this combination that the marketing page and docs don't make obvious?* Output is 3–5 non-obvious risks.

After the cross-check the user has three real options: **proceed with the leader and absorb the risks into the register**, **swap to runner-up** (and re-run the cross-check on the new leader), or **swap to third place**. The third option is rare; if it never happens across many runs, the cross-check has degraded into a ritual and should be rewritten.

Two additional techniques (no skill required, raw prompts) belong in the same toolbox: forcing the model to compare three alternatives in a markdown table (structure beats "the same answer in different words"), and role-rotation (the same decision through a frontend dev's, security person's, and cost owner's eyes — surface the cost each role pays and propose alternatives if any of them flinch).

### CLI vs MCP for live-infra operability

After deploy, the agent needs a way to talk to the running platform. Two paths, complementary not competing:

- **CLI** (`wrangler`, `flyctl`, `vercel`, `gh`) — explicit and auditable, output stays in the terminal, safer defaults for irreversible actions (e.g. `netlify deploy` is draft by default; `--prod` must be passed). Best for MVP: minimal setup, low context cost (no tool schemas pre-loaded), and the agent has to know the command (which is where a per-tool skill helps).
- **MCP** — a dedicated server exposing structured tools with schemas (`pages_deployments_list`, etc.). Each connected MCP server adds tool definitions to the context window, so cost compounds across servers. Earns its keep when the agent makes many discovery-style queries against live state (logs, deployment diffs) and structured JSON beats parsing CLI output.

Sensible default: start with CLI, add MCP when you notice a recurring pattern of `--help` traversal the agent has to do to answer a class of questions. Anthropic's own [building-agents-that-reach-production](https://claude.com/blog/building-agents-that-reach-production-systems-with-mcp) framing is "API, CLI, and MCP are three complementary paths" — pick by task, not by hype.

### Production-access boundary (minimal permissions, human-on-irreversibles)

Both CLI and MCP can give the agent direct access to production. The lesson sets a default posture:

- **Tokens are scoped, not master keys.** On Cloudflare: an API token limited to Pages or Workers for one project, no DNS, no Workers Secrets for unrelated projects, no billing. AWS / GCP equivalent: scoped IAM role with `console-only-user` or read-only on production, full access on staging.
- **Tokens live in env vars, not in `.mcp.json` committed to the repo.** The agent picks them up via the MCP server or CLI's env-discovery, not via plaintext in conversation.
- **Destructive actions are human-only.** Drop a database, rotate a primary secret, delete a project — those are panel-by-hand operations, even if the agent suggests them. Manual click costs 30 seconds; cleanup after an automated mistake costs hours.

This is the MVP posture. As the project matures, the natural evolution is staging gets full agent access, production becomes read-only — covered in later modules.

### Foundation paths used by this lesson

- `context/foundation/tech-stack.md` — input (Lesson 2 hand-off, hard constraints)
- `context/foundation/prd.md` — input (Lesson 1 hand-off, soft weights)
- `context/foundation/infrastructure.md` — output (the third foundation contract)
- `context/deployment/deploy-plan.md` — output of Plan Mode deploy (audit trail of "what was supposed to happen")
- `context/foundation/lessons.md` — recurring rules & pitfalls (use `/10x-lesson` from Lesson 4 if you spot a class of agent failure during research or deploy)
- `docs/reference/contract-surfaces.md` — load-bearing names registry

### Universal language

The shipped skill carries no 10xDevs / cohort / certification references. The candidate platform list (Cloudflare, Vercel, Netlify, Fly.io, Railway, Render) is the starting research lens, not a recommendation set — the scoring + interview + cross-check pipeline is what's load-bearing, and a platform absent from the default list can be added by extending the research step. The five agent-friendly criteria are the artifact's true core; `/10x-infra-research` re-reads them from `references/agent-friendly-criteria.md` so they evolve as platforms do.

Skills must not write to `context/archive/`. Archived changes are immutable; if a resolved target path starts with `context/archive/`, abort with: "This change is archived. Open a new change with `/10x-new` instead."

<!-- END @przeprogramowani/10x-cli -->
