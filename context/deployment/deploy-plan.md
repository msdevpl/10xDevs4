# Deploy record: Zgłoszenia Wspólnoty on Azure (MVP)

The as-deployed record that the 10x chain and CLAUDE.md read downstream. The step-by-step history, with every checkbox and deviation, is the tracker: [`context/changes/deployment/deployment-plan.md`](../changes/deployment/deployment-plan.md). Day-to-day operations: [`runbook.md`](runbook.md). The platform decision: [`context/foundation/infrastructure.md`](../foundation/infrastructure.md).

State as of **2026-12-04**, updated 2026-12-06 by the change `sql-walking-skeleton` (the API uses the database, migrations run in CI).

## What is deployed

| Part | Resource | Region | Notes |
|---|---|---|---|
| API | Container App `ca-zgloszenia-api-mvp` in environment `cae-zgloszenia-mvp` | polandcentral | Consumption, 0.25 vCPU / 0.5 GB, replicas 0–1, system-assigned identity, probes on `/health` (startup timeout 10 s, readiness 3 s; `infra/azure/containerapp.probes.yaml`) |
| Client | Static Web App `swa-zgloszenia-mvp` (Free) | eastus2 | westeurope refused new customers. It only holds static files, which are served from the edge |
| Database | Azure SQL `sql-zgloszenia-mvp-qkxd`, DB `sqldb-zgloszenia-mvp` (Basic) | swedencentral | Entra-only auth, no SQL passwords; polandcentral is restricted for this subscription. Schema from EF Core migrations, applied by the `migrate` job in `deploy.yml` |
| Logs | Log Analytics `log-zgloszenia-mvp` | polandcentral | 30-day retention, 0.5 GB/day cap |
| Resource group | `rg-zgloszenia-mvp` | polandcentral | |
| Image | `ghcr.io/msdevpl/zgloszenia-api:<commit-sha>` | GHCR | Public package, linked to the repo |

- Subscription: **Visual Studio Professional** (`382fa46d-aba8-43dd-8dd7-c3f447db7f97`). The Pay-As-You-Go one is frozen for inactivity. VS licences cover dev/test and the subscription has a spending limit, so move production to a paid subscription before real residents rely on it.
- API URL: `https://ca-zgloszenia-api-mvp.thankfulplant-64cb81ea.polandcentral.azurecontainerapps.io`
- Client URL (`SWA_HOST`): `https://lemon-wave-089137b0f.3.azurestaticapps.net`
- First image (manual, from the PR A merge commit): `4bfacc18909b03cf19ef974064faa04bdc001e90`.
- First image built by CI (PR B merge commit): `7a39d503ed9d7d66be6d28d0209524b3bc9876ee`, serving production after the manual run `47351179370`.

## Pipeline

- `.github/workflows/ci.yml` (pull requests): build, test, format check, client publish and an image build without push.
- `.github/workflows/deploy.yml` (push to `main`, or manual): test → push image and apply EF Core migrations (`migrate`, in parallel) → deploy API with an automatic rollback on a failed smoke test → deploy client. `paths-ignore` skips docs, `context/`, `infra/` and agent-tooling changes.
- Azure login is OIDC only: Entra app `gh-zgloszenia-deploy-mvp` (Contributor on `rg-zgloszenia-mvp` only, no client secret) with two federated credentials for the `production` environment. The job's subject is ID-based (`repo:msdevpl@128752254/10xDevs4@1472444586:environment:production`).
- GitHub environment `production` allows deployments from `main` only.

## Secrets and config that are wired (names only, no values)

| Where | Name | Purpose |
|---|---|---|
| GitHub environment `production` | `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID` | OIDC login |
| Container App secret | `sql-conn` | Connection string (managed identity, no password); exposed as `ConnectionStrings__Default`. Used by `AppDbContext` and the `database` check in `/health` |
| Container App env | `ASPNETCORE_ENVIRONMENT`, `Cors__AllowedOrigins__0` | Runtime config (the SWA origin) |
| Client config | `ApiBaseAddress` in `appsettings.Production.json` | API URL (not a secret, committed) |
| Azure SQL | database user `ca-zgloszenia-api-mvp` | `db_datareader` and `db_datawriter` only |
| Azure SQL | database user `gh-zgloszenia-deploy-mvp` | The CI identity for the `migrate` job: `db_ddladmin`, `db_datareader`, `db_datawriter` (`infra/azure/sql/ci-migrations-user.sql`) |

Not wired yet: JWT key, SendGrid or ACS e-mail, Azure OpenAI (phases 8–9), Data Protection keys in the database (roadmap S-01).

## Results

- Smoke tests passed in production, including the browser checks (live Weather page over a WebSocket, deep links).
- Rollback drill (2026-12-04): after `az containerapp update --image <previous-sha>` the new revision was Healthy after **61 s**. The automatic rollback inside `deploy.yml` hasn't been exercised yet.
- Budget `budget-zgloszenia-mvp`: 15 EUR per billing month on the resource group, with actual-spend alerts at 50%, 80% and 100% to an action group.

## Deviations from the original plan

- Subscription switched to Visual Studio Professional (the other one is frozen).
- SQL in swedencentral and the Static Web App in eastus2, because of region restrictions for this subscription.
- Resource names carry an `-mvp` suffix.
- `containerapp create` runs without `--registry-server` (the CLI needs credentials with it, and the image is public).
- The first deploy.yml run failed on GHCR `write_package` and then on the ID-based OIDC subject. Both were fixed (package Write access for the repo, the `gh-production-ids` credential).

## Open items

- ⏳ Phase 6: the 48 h cost check (around 2026-12-06).
- ✅ Phase 7 (EF Core + Azure SQL wiring) was delivered by the change `sql-walking-skeleton`, except Data Protection, which moves to S-01.
- ⏸ Phase 8 (Azure OpenAI), Phase 9 (e-mail provider decision). Each starts with its feature; the checklists are in the tracker.
- Optional and not done: SWA PR previews (they are UI-only, with a 3-environment cap).
