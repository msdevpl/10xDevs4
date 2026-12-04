---
project: zgloszenia-wspolnoty
researched_at: 2026-12-03
recommended_platform: Microsoft Azure (Container Apps + Static Web Apps + Azure SQL Database)
runner_up: Fly.io
context_type: mvp
tech_stack:
  language: C# (.NET 10)
  framework: ASP.NET Core Web API + Blazor WebAssembly (standalone)
  runtime: Linux container (API), static files (client)
---

## Recommendation

**Deploy on Microsoft Azure: API on Azure Container Apps (Poland Central), Blazor WASM client on Azure Static Web Apps (Free), data on Azure SQL Database.**

> **Amendment 2026-12-04 (deploy preflight, user decision):** the deployment uses the *Visual Studio Professional* subscription, because the Pay-As-You-Go one is frozen for inactivity. That subscription is restricted from creating Azure SQL servers in Poland Central (and in West Europe, Germany West Central and North Europe), so **Azure SQL runs in Sweden Central**. The API, Log Analytics and the Container Apps environment stay in Poland Central, and Static Web Apps uses East US 2 (it isn't offered in Poland Central, and West Europe refused new customers on 2026-12-04). The SWA region only affects the static files and metadata, which are served from the global edge. Data stays in the EU. Details are in `context/changes/deployment/deployment-plan.md`.

Azure is the only researched platform that hosts the stack's hard constraint, SQL Server via EF Core, as a managed service in the same region and vendor as the API. The developer preferred co-located services and already has hyperscaler (Azure) experience. It scores Pass on CLI, managed runtime, deploy API and MCP (Azure MCP Server GA), with a Partial on agent-readable docs (no `llms.txt`, but the free Learn MCP Server returns docs as markdown). At this traffic (one housing community, low QPS) the expected bill is roughly $0–10/month, so the cost and DX trade-off (developer answered "roughly equal") does not favour an alternative strongly enough to justify switching databases or clouds.

Interview answers that shaped the decision (2026-12-03):

- Persistent connections: not strictly required. SignalR is designed in but may not ship in the MVP, so it was treated as a soft weight, not a hard filter.
- Cost vs DX: roughly equal.
- Familiarity: AWS / GCP / Azure.
- Geography: single region (Poland / EU).
- Service co-location: preferred.

## Platform Comparison

Hard filters applied first: the API is a .NET 10 Linux container, and SQL Server is the chosen database.

| Platform | CLI-first | Managed/Serverless | Agent-readable docs | Stable deploy API | MCP / Integration | Stack fit | Result |
|---|---|---|---|---|---|---|---|
| **Azure** (ACA + SWA + SQL) | Pass | Pass | Partial | Pass | Pass | Native SQL Server, Poland Central | **1st** |
| **Fly.io** | Pass | Pass | Pass | Pass | Partial | No SQL Server, no Warsaw region | **2nd** |
| **Render** | Partial | Pass | Pass | Pass | Pass | No SQL Server (Postgres only) | **3rd** |
| Cloudflare (Containers + static assets) | Pass | Partial | Pass | Pass | Pass | No SQL Server, outbound TCP beta | 4th |
| Railway | Partial | Pass | Pass | Pass | Partial | SQL Server only via unstable community templates | 5th |
| Vercel | Pass | Partial | Pass | Partial | Pass | .NET only via Container runtime (beta) | Dropped |
| Netlify | Pass | Pass | Pass | Pass | Pass | No .NET runtime at all | Dropped |

Notes per platform (all statuses checked 2026-12-03):

- **Azure.**
  - Container Apps runs any Linux image. Its ingress supports HTTP/1.1, HTTP/2 and WebSocket, terminates TLS and has a 240 s request timeout.
  - CLI: `az containerapp update --image`, `az containerapp logs show --follow`, `swa deploy`.
  - Only the Static Web Apps plan change is portal-only.
  - Free grants: Container Apps gives 180k vCPU-s, 360k GiB-s and 2M requests per month. The Azure SQL free offer has been GA since Feb 2025 (100k vCore-s per database per month). Azure SQL Basic DTU costs about $4.90/month.
  - Agent tooling: Azure MCP Server 3.0 (GA, 2026-10-12), Learn MCP Server (free, markdown docs), and `azd` supports `containerapp` + `staticwebapp` hosts.
  - Docs Partial: no `llms.txt` on learn.microsoft.com, and the `-pr` docs source repos aren't publicly reachable.
- **Fly.io.**
  - Excellent `flyctl` and MDX docs on GitHub plus `llms.txt`. The Free plan was relaunched 2026-11-23 ($5 usage/month with a card).
  - WebSockets are GA.
  - No managed SQL Server. The Warsaw region (`waw`) is deprecated, so the closest regions are `fra` and `ams`.
  - Rollback is `fly deploy --image <previous>` (no dedicated command, and it doesn't revert secrets).
  - `fly mcp server` is **experimental**.
- **Render.**
  - Docker support, Frankfurt region GA, `llms.txt` plus `.md` pages, hosted MCP server (Blueprint tools **early access**), `render.yaml` Blueprints GA.
  - The CLI can't roll back (dashboard or API only), and log tailing via the CLI is unconfirmed.
  - Free web services sleep after 15 min, with about a 1 min cold start.
  - No SQL Server: Postgres only, and the free Postgres instance expires after 30 days.
- **Cloudflare.**
  - Containers have been GA since 2026-04-13 on the Workers Paid plan ($5/month), with EU jurisdiction placement available.
  - WebSockets are proxied through Durable Objects, and outbound raw TCP (`connect()`) is **public beta**, which matters for SQL Server on port 1433.
  - It would host the static Blazor client well (`not_found_handling = "single-page-application"`).
  - The extra architectural indirection fails the "managed and simple" bar for this stack.
- **Railway.**
  - Good DX and `llms.txt`.
  - No CLI rollback (dashboard only, within 72 h image retention on Hobby).
  - SQL Server exists only as community templates that need workarounds (trace flag 1800) and about 2 GB RAM (around $25–35/month).
  - Volume backups are "still under development", and the DPA gives no contractual EU data residency.
- **Vercel.** .NET runs only through the Container runtime, which is **beta**. The Hobby tier is non-commercial only. It is fine for static hosting but dropped for the API.
- **Netlify.** No .NET or Docker path (Netlify Server is Node-only and in **early access**), so it was dropped for the API. It could host the static client.

### Shortlisted Platforms

#### 1. Azure: Container Apps + Static Web Apps + Azure SQL (Recommended)

This is the only option with native, managed SQL Server in the same region (Poland Central), so the existing EF Core SQL Server provider, migrations and docker compose local setup carry over unchanged. Data stays in one EU region under one DPA, which matters for GDPR with personal data in ticket descriptions. The developer already knows Azure. Azure OpenAI (FR-022) is available in the same tenant (Data Zone Standard EU in Poland Central). Cost at MVP traffic is close to free, and the agent tooling is GA (Azure MCP Server, Learn MCP, `az`/`azd`).

#### 2. Fly.io

It has the best pure developer experience: single binary CLI, fast deploys, cheap machines and docs in GitHub. It scored second because it lacks SQL Server. Using it means either a cross-cloud connection to Azure SQL (latency, egress, two vendors) or migrating EF Core to Npgsql and Postgres, and the nearest region is Frankfurt, not Warsaw. Its MCP integration is experimental.

#### 3. Render

It has strong agent-readable docs (`llms.txt`, `.md` per page), a hosted MCP server and declarative Blueprints, with Frankfurt as its EU region. It scored third because it shares Fly's database problem (Postgres only) and has a weaker operational loop: rollback isn't available from the CLI, and the free tier's 1-minute cold start conflicts with the PRD's "the page responds immediately" requirement.

## Anti-Bias Cross-Check: Azure (Container Apps + Static Web Apps + Azure SQL)

### Devil's Advocate: Weaknesses

1. **Rollback is not a one-liner in single-revision mode.** Traffic-split rollback needs multiple-revision mode, and session affinity (needed for SignalR at more than one replica) only works in single-revision mode, so the two are mutually exclusive. The practical rollback is redeploying the previous image tag: `az containerapp update --image ghcr.io/...:<previous-sha>`. Deployment labels and `--max-inactive-revisions` are still **preview**.
2. **Double cold start.** If the API scales to zero *and* the database is the free serverless offer (auto-pause), the first request after idle waits for a container start plus a database resume, which can take many seconds. That violates the PRD's non-functional requirement for immediate feedback, and it is worst at night, when a P1 is reported.
3. **The first-time identity setup is heavier than on a PaaS.** GitHub Actions needs a service principal or a federated OIDC credential, RBAC role assignments and a resource group. A misconfigured role assignment blocks deploys with opaque 403s.
4. **A private GHCR image needs a registry credential with an expiry.** A GitHub PAT stored as a Container Apps registry secret expires, and the next deploy fails on image pull, possibly during a hotfix.
5. **Poland Central offers Azure OpenAI only as Data Zone Standard (EU).** Inference may be processed anywhere in the EU data zone, not strictly in Poland. That is acceptable for GDPR, but it must be stated accurately in the privacy notice.

### Pre-Mortem: How This Could Fail

Six months in, the Azure deployment is considered a failure. To save five dollars, the team ran the API with scale-to-zero and used the free serverless Azure SQL tier, so the first resident report each morning hung for 15–20 seconds while both woke up. Residents concluded the app "doesn't work" and went back to phoning the manager. The Container Apps environment had quietly created a Log Analytics workspace with default ingestion, and the first real invoice was $30 instead of near zero. A broken release took an hour to revert, because nobody had decided how rollback works in single-revision mode. In March the GHCR token used for image pulls expired, and the hotfix for a P1 alert bug failed to deploy. Later someone raised `maxReplicas` to 3 "for resilience" without enabling session affinity, and SignalR silently lost messages. Data Protection keys were never persisted, so password-reset links broke after every deploy. None of these was fatal on its own. Together, they turned a single-community MVP into an operational burden for a solo after-hours developer.

### Unknown Unknowns

- **Log Analytics cost.** The Container Apps environment sends console and system logs to a Log Analytics workspace, and ingestion is billed per GB. Set a daily cap and short retention, or that becomes the biggest line on the bill.
- **ASP.NET Core Data Protection.** Keys aren't persisted across replicas or revisions by default, so Identity tokens (password reset, email confirmation) break after a deploy. Persist the keys to the database (EF Core) or Blob storage.
- **Forwarded headers and duplicate CORS.** Without `UseForwardedHeaders` the app thinks requests are HTTP. Container Apps also has its own CORS setting, so use exactly one CORS layer: the app's policy with `AllowCredentials()`.
- **Static Web Apps Free limits and build.** The Free tier allows 250 MB per app, offers no SLA and no overage, and the plan change is portal-only. The Oryx build has no documented .NET 10 support, so build with `dotnet publish` in CI and upload the output (`skip_app_build: true` or `swa deploy`).
- **Container Apps Express is a trap here.** It went GA in Sep 2026, but it has no custom domains, session affinity, Key Vault references or traffic splitting. Use the standard Consumption environment.

## Operational Story

- **Preview deploys**:
  - Static Web Apps creates a staging environment with its own URL for each PR when deployed via `Azure/static-web-apps-deploy@v1`, and it is closed when the PR closes.
  - The API has no automatic per-PR preview. PRs run `dotnet test` (in-memory `WebApplicationFactory`) only, and the single production Container App is updated on merge to `main`.
  - Preview URLs are public, so don't seed real resident data outside production.
- **Secrets**:
  - Runtime secrets live as Container Apps secrets referenced by env vars: JWT signing key, SQL connection string (or managed identity), SendGrid key, Azure OpenAI key, and the GHCR pull credential.
  - CI credentials are stored as GitHub Actions secrets, preferably a federated OIDC credential instead of a client secret.
  - Locally, secrets stay in `dotnet user-secrets`.
  - Rotation: `az containerapp secret set` followed by a new revision via `az containerapp update`.
  - Only the developer (subscription Owner) can read them.
- **Rollback**:
  - API: `az containerapp update -n <app> -g <rg> --image ghcr.io/<owner>/<image>:<previous-sha>`. It takes about 1–3 minutes, and images are tagged by commit SHA so the previous tag is always known.
  - Client: re-run the Static Web Apps deploy for the previous commit.
  - EF Core migrations are **not** rolled back automatically. Keep migrations additive (expand/contract) so the previous image still works against the new schema.
- **Approval**:
  - A human is required for:
    - the first production deploy and any infra-shape change (scale rules, `maxReplicas`, ingress, SKU),
    - rotating the JWT signing key or SQL credentials,
    - applying destructive migrations or dropping or restoring the database,
    - changing Static Web Apps or Azure SQL plans,
    - anything that costs money.
  - An agent may unattended: read logs and metrics, run `az ... show/list`, trigger the standard GitHub Actions deploy of an already-reviewed merge, and roll back to the previous image tag on a failed health check.
- **Logs**:
  - Runtime: `az containerapp logs show -n <app> -g <rg> --follow` (console) or `--type system`. Revisions: `az containerapp revision list -n <app> -g <rg> -o table`.
  - Pipeline: `gh run list` and `gh run view <id> --log-failed`.
  - Structured queries: Azure MCP Server (Monitor / Log Analytics tools, GA) with read-only RBAC (`Reader` + `Log Analytics Reader`).

## Risk Register

| Risk | Source | Likelihood | Impact | Mitigation |
|---|---|---|---|---|
| Cold start of API plus DB resume makes the first request after idle take more than 10 s | Devil's advocate / Pre-mortem | H | M | Use Azure SQL Basic DTU (no auto-pause, about $5/month) as `tech-stack.md` already specifies. Accept API scale-to-zero at first, and set `minReplicas=1` (about $4–5/month) if morning latency is noticed. |
| Rollback undefined in single-revision mode, so slow recovery | Devil's advocate / Pre-mortem | M | H | Tag images by commit SHA and document the `az containerapp update --image <prev-sha>` rollback in `deploy-plan.md`. Keep migrations additive. |
| Unbounded Log Analytics ingestion inflates the bill | Unknown unknowns / Pre-mortem | M | M | Set a daily ingestion cap and 30-day retention on the workspace, plus a subscription budget alert (e.g. $15/month). |
| GHCR pull credential (PAT) expires, so deploys fail on image pull | Devil's advocate / Pre-mortem | M | M | Make the GHCR package public (the image contains no secrets), or switch to ACR Basic (about $5/month) with managed-identity pull. Add a calendar reminder for PAT expiry. |
| `maxReplicas > 1` without session affinity silently breaks SignalR | Pre-mortem / Research finding | L | M | Already a CLAUDE.md tripwire: keep `maxReplicas=1` for the MVP, and in the same PR enable sticky sessions (single-revision mode) or Azure SignalR Service when raising it. |
| Data Protection keys not persisted, so Identity tokens break after a deploy | Unknown unknowns / Pre-mortem | M | M | `AddDataProtection().PersistKeysToDbContext<...>()` in Infrastructure, covered by an integration test. |
| Missing forwarded headers or duplicate CORS config leads to HTTP redirects or CORS failures | Unknown unknowns | M | L | Add `UseForwardedHeaders` (`XForwardedFor | XForwardedProto`). Use only the app CORS policy and leave Container Apps CORS off. |
| Static Web Apps Oryx build breaks on .NET 10 | Unknown unknowns / Research finding | M | L | Build with `dotnet publish` in GitHub Actions and deploy with `skip_app_build: true`. Add `staticwebapp.config.json` with `navigationFallback`. |
| Azure OpenAI in Poland Central is only Data Zone Standard (EU), not regional (region-limited, checked 2026-12-03) | Devil's advocate / Research finding | L | L | Describe processing as "EU data zone" in the privacy notice, or deploy the model in Sweden Central (regional Standard) if strict single-region processing is required. |
| SQL firewall "Allow Azure services" exposes the DB to any Azure tenant | Research finding | M | M | Prefer managed identity plus Entra-only auth for the Container App. If using a connection string, restrict the firewall to the Container Apps environment's outbound IPs. |
| First-time OIDC/RBAC setup for GitHub Actions eats an evening | Devil's advocate | M | L | Use `azd` or the `az ad app federated-credential create` flow from Microsoft Learn, scoped to one resource group (Contributor on the RG only). |
| Preview features (deployment labels, `--max-inactive-revisions`) change behaviour | Research finding | L | L | Don't depend on them for the MVP. Rollback uses image tags (GA). |
| API (Poland Central) and Azure SQL (Sweden Central) are in different regions, so each DB round trip costs about 20–30 ms more, plus a small inter-region egress charge (added 2026-12-04) | Research finding | H | L | Accepted for the MVP. Avoid N+1 queries in EF Core (use `Include`/projections). Move the API to Sweden Central, or ask support to lift the Poland Central SQL restriction, if latency shows up. |
| The VS Professional subscription has a monthly credit with a spending limit, and its licence covers dev/test (added 2026-12-04) | Research finding | M | H | Budget alert on the resource group. If the credit runs out, resources are disabled until the next billing month. Move production to a paid subscription (unfreeze Pay-As-You-Go) before real residents depend on the app. |

## Getting Started

1. **Prerequisites** (verify against the pinned SDK in `global.json` before running):
   - `brew install azure-cli` (or `winget install Microsoft.AzureCLI`), then `az login`.
   - `az extension add --name containerapp --upgrade`.
   - `az provider register --namespace Microsoft.App` and `az provider register --namespace Microsoft.OperationalInsights`.
   - `npm i -g @azure/static-web-apps-cli` for manual client deploys.
2. **Provision in Poland Central** (resource group, Log Analytics workspace with a daily cap, Container Apps environment, Azure SQL server and Basic database, Static Web App on the Free plan):
   - `az group create -n rg-zgloszenia -l polandcentral`
   - `az containerapp env create -n cae-zgloszenia -g rg-zgloszenia -l polandcentral`
   - `az sql server create ...` followed by `az sql db create ... --service-objective Basic`
   - `az staticwebapp create -n swa-zgloszenia -g rg-zgloszenia --sku Free`
3. **Ship the API image.** Add a multi-stage `Dockerfile` for `src/ZgloszeniaWspolnoty.Api` (`mcr.microsoft.com/dotnet/sdk:10.0` to build, `mcr.microsoft.com/dotnet/aspnet:10.0` to run, listening on 8080). Build and push to GHCR as `:<git-sha>`, then:
   ```
   az containerapp create -n ca-zgloszenia-api -g rg-zgloszenia --environment cae-zgloszenia \
     --image ghcr.io/<owner>/zgloszenia-api:<sha> --target-port 8080 --ingress external \
     --min-replicas 0 --max-replicas 1
   ```
   Add secrets and env vars (`ConnectionStrings__Default`, `Jwt__SigningKey`, `Cors__AllowedOrigins__0=https://<swa-host>`) and readiness and startup probes on `/health`.
4. **Ship the client:**
   - `dotnet publish src/ZgloszeniaWspolnoty.Client -c Release -o publish/client`
   - Add `wwwroot/staticwebapp.config.json` with `navigationFallback` that excludes `/_framework/*`.
   - Set `ApiBaseAddress` in `wwwroot/appsettings.Production.json` to the Container App FQDN.
   - Deploy with `swa deploy publish/client/wwwroot --env production --deployment-token <token>`.
5. **Automate.** Add GitHub Actions on merge to `main`: test, build and push the image, `azure/container-apps-deploy-action@v1`, and `Azure/static-web-apps-deploy@v1` with `skip_app_build: true`. Use an OIDC federated credential scoped to `rg-zgloszenia`. Plan this step in Plan Mode and save it as `context/deployment/deploy-plan.md`.

## Out of Scope

The following were not evaluated in this research:
- Docker image configuration
- CI/CD pipeline setup
- Production-scale architecture (multi-region, HA, DR)
