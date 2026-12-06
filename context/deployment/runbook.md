# Runbook: Zgłoszenia Wspólnoty on Azure (MVP)

Resource names come from `infra/azure/env.sh` (`source infra/azure/env.sh`; in zsh write `${VAR}` before a colon).
The tracker with the history is `context/changes/deployment/deployment-plan.md`.

## Deploy

- Push or merge to `main` runs `.github/workflows/deploy.yml`: test → image and migrate (in parallel) → deploy API → deploy client. See [Migrations](#migrations).
- Docs, `context/`, `infra/`, `*.md` and agent-tooling changes are skipped by `paths-ignore`.
- Manual run for any commit: `gh workflow run deploy.yml --ref main` (or `--ref <branch>`; the `production` environment only allows `main`).
- Watch: `gh run watch <id> --exit-status`. Failed logs: `gh run view <id> --log-failed`.

## Roll back

API (image tags are commit SHAs, never `latest`):

```bash
source infra/azure/env.sh
az containerapp update -n $APP -g $RG --image ${IMAGE}:<previous-sha>
az containerapp revision list -n $APP -g $RG -o table      # wait for Healthy
curl -sf --max-time 10 https://$(az containerapp show -n $APP -g $RG --query properties.configuration.ingress.fqdn -o tsv)/health
```

- Drill 2026-12-04 (`7a39d503` → `4bfacc18`): `update` returned in 19 s and the new revision was **Healthy after 61 s**.
- One end-to-end measurement showed 304 s until the first `200`, but that `curl` had no `--max-time` and one request hung. Always use `--max-time`.
- Roll forward the same way with the newer SHA (the `update` returned in 18 s).
- `deploy.yml` rolls back to the previous image by itself when the smoke test fails (the job still fails).
- Revert the code in git too, otherwise the next push to `main` deploys the bad commit again.

Client: run `deploy.yml` with `workflow_dispatch` on the previous good commit (the API is redeployed with that commit's image, which is fine for the MVP).

## Migrations

The `migrate` job in `deploy.yml` applies pending EF Core migrations to Azure SQL before the new image goes live.

- **Order:** `test` → `image` and `migrate` in parallel → `deploy-api` (needs both) → `deploy-client`. A failed `migrate` stops the deploy, and production keeps the old image on the old schema.
- **Steps:** `dotnet tool restore` → `dotnet ef migrations bundle … --self-contained -r linux-x64 -o efbundle` → OIDC `azure/login` → temporary firewall rule `gh-<run_id>-<run_attempt>` for the runner's IP → `./efbundle --connection "…;Authentication=Active Directory Default;…"` → delete the rule (`if: always()`).
- **Identity:** the CI app `gh-zgloszenia-deploy-mvp` (same OIDC login as `deploy-api`), as the database user `[gh-zgloszenia-deploy-mvp]` with `db_ddladmin`, `db_datareader` and `db_datawriter`. The app identity `[ca-zgloszenia-api-mvp]` stays on `db_datareader` and `db_datawriter`, with no DDL rights.
- **Schemas:** the account tables (all ASP.NET Core Identity tables and `RefreshTokens`) live in schema `identity`; every other table, including `__EFMigrationsHistory`, lives in `dbo`. `IDENTITY` is a reserved word in T-SQL, so raw SQL (sqlcmd, scripts in `infra/azure/sql/`, ad-hoc checks) must bracket it: `SELECT Name FROM [identity].AspNetRoles`. Unbracketed, SQL Server fails with `Msg 156: Incorrect syntax near the keyword 'identity'`. EF Core brackets it on its own, so migrations and app code need nothing.
- **A rollback doesn't undo a migration.** Rolling the API back runs the old code on the new schema, which is why migrations stay additive. Reverting a migration is a human-approved, hand-written change, never part of a rollback.
- Run the same bundle locally (it is linux-x64; on macOS use `dotnet ef database update` with `--connection` instead):

```bash
dotnet tool restore
dotnet ef migrations bundle --project src/ZgloszeniaWspolnoty.Infrastructure --startup-project src/ZgloszeniaWspolnoty.Api --self-contained -r linux-x64 -o efbundle --force
rm efbundle                                                               # never commit it
```

Leftover firewall rules (a cancelled run can skip the delete step):

```bash
source infra/azure/env.sh
az sql server firewall-rule list -g $RG -s $SQL -o table                  # expect only AllowAzureServices
az sql server firewall-rule list -g $RG -s $SQL --query "[?starts_with(name, 'gh-')].name" -o tsv \
  | xargs -r -n1 az sql server firewall-rule delete -g $RG -s $SQL -n      # delete leftover gh-* rules
```

Deleting resources is a human-only action, so ask before running the delete line. Never delete `AllowAzureServices`: the API reaches the database through it.

Diagnosis:

- **`Login failed for token-identified principal`:** the database user `[gh-zgloszenia-deploy-mvp]` is missing or misspelled, or the token is for the wrong tenant. Check it with the verify query at the end of `infra/azure/sql/ci-migrations-user.sql`, and re-run the script if needed (see below).
- **Error 40615 (`Cannot open server … requested by the login`):** the runner's IP isn't allowed yet. Check that the "Allow the runner through the SQL firewall" step passed; a new rule can take a short while to apply, so re-run the job.
- **`AuthorizationFailed` on `firewall-rule create`:** the CI app has lost Contributor on `rg-zgloszenia-mvp`.
- **The migration itself fails:** its transaction rolls it back (unless it uses `suppressTransaction`), and `deploy-api` didn't run, so production keeps the old image. Fix the migration in a new PR.

### CI database user (one-time, needs the user's approval)

`infra/azure/sql/ci-migrations-user.sql` creates `[gh-zgloszenia-deploy-mvp]` in `sqldb-zgloszenia-mvp` and adds it to `db_ddladmin`, `db_datareader` and `db_datawriter`. It is idempotent. Creating a database user is an identity and RBAC change, so an agent runs it **only after the user explicitly approves it**:

```bash
source infra/azure/env.sh
RULE=dev-$(date +%Y%m%d)
IP=$(curl -sf --max-time 10 https://api.ipify.org)
az sql server firewall-rule create -g $RG -s $SQL -n $RULE --start-ip-address $IP --end-ip-address $IP -o none
sqlcmd -S $SQL.database.windows.net -d $DB --authentication-method ActiveDirectoryDefault -i infra/azure/sql/ci-migrations-user.sql
#   the script ends with a sys.database_role_members query: expect db_datareader, db_datawriter, db_ddladmin
az sql server firewall-rule delete -g $RG -s $SQL -n $RULE
```

- Run it as the SQL Entra admin (your `az login`).
- If `CREATE USER` returns "Principal could not be resolved", use the fallback in the script's comment: `CREATE USER [gh-zgloszenia-deploy-mvp] FROM EXTERNAL PROVIDER WITH OBJECT_ID = 'ed943472-1384-466a-aeb5-cb0395ca2446'` (the service principal's object id).
- `sqlcmd` login error 40615 means the `dev-<date>` rule is missing for your current IP.

## Logs and state

```bash
az containerapp logs show -n $APP -g $RG --tail 50 --format text           # app (add --follow to stream)
az containerapp logs show -n $APP -g $RG --type system --format json      # platform events (json only)
az containerapp revision list -n $APP -g $RG -o table
az containerapp exec -n $APP -g $RG                                       # shell in the container (regular aspnet image)
```

- Log Analytics `log-zgloszenia-mvp`: 30-day retention, 0.5 GB/day cap.
- Probes on `/health` (reference copy: `infra/azure/containerapp.probes.yaml`): Startup with a 10 s timeout, period 3 s, 10 failures; Readiness with a 3 s timeout. `/health` checks the database with an 8 s limit, and the first Entra token plus the connection to swedencentral can take 5–10 s. Check the live values with `az containerapp show -n $APP -g $RG --query "properties.template.containers[0].probes"`.
- The expected warning `Failed to determine the https port for redirect` is harmless (TLS ends at the ingress).

## Tripwires

- **`maxReplicas > 1` needs session affinity** (or Azure SignalR Service) **in the same PR** (CLAUDE.md). Keep `maxReplicas=1` for the MVP.
- **Keep EF migrations additive.** A rollback runs the old code against the new schema. Drop or rename a column only with a human-approved expand/contract split.
- An unchanged image tag creates no new revision, so always deploy with a SHA tag.
- The first request after scale-to-zero can take 10–50 s.
- OIDC: the job presents the subject `repo:msdevpl@128752254/10xDevs4@1472444586:environment:production`. Both credentials (`gh-production`, `gh-production-ids`) exist on the Entra app `gh-zgloszenia-deploy-mvp`.

## Human-only actions

Infra shape (replicas, ingress, SKU), RBAC and identity changes, secret rotation, budget changes, destructive migrations and deleting anything.
