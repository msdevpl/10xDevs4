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
- **Steps:** `dotnet tool restore` → `dotnet restore src/ZgloszeniaWspolnoty.Api` (the bundle command builds without restoring, so a fresh runner fails with NETSDK1004 without it) → `dotnet ef migrations bundle … --self-contained -r linux-x64 -o efbundle` → OIDC `azure/login` → temporary firewall rule `gh-<run_id>-<run_attempt>` for the runner's IP → `./efbundle --connection "…;Authentication=Active Directory Default;…"` → delete the rule (`if: always()`).
- **Identity:** the CI app `gh-zgloszenia-deploy-mvp` (same OIDC login as `deploy-api`), as the database user `[gh-zgloszenia-deploy-mvp]` with `db_ddladmin`, `db_datareader` and `db_datawriter`. The app identity `[ca-zgloszenia-api-mvp]` stays on `db_datareader` and `db_datawriter`, with no DDL rights.
- **Schemas:** the account tables (all ASP.NET Core Identity tables and `RefreshTokens`) live in schema `identity`; every other table, including `__EFMigrationsHistory`, lives in `dbo`. `IDENTITY` is a reserved word in T-SQL, so raw SQL (sqlcmd, scripts in `infra/azure/sql/`, ad-hoc checks) must bracket it: `SELECT Name FROM [identity].AspNetRoles`. Unbracketed, SQL Server fails with `Msg 156: Incorrect syntax near the keyword 'identity'`. EF Core brackets it on its own, so migrations and app code need nothing.
- **A rollback doesn't undo a migration.** Rolling the API back runs the old code on the new schema, which is why migrations stay additive. Reverting a migration is a human-approved, hand-written change, never part of a rollback.
- Run the same bundle locally (it is linux-x64; on macOS use `dotnet ef database update` with `--connection` instead):

```bash
dotnet tool restore
dotnet restore src/ZgloszeniaWspolnoty.Api                               # bundle builds without restoring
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

**Accepted trade-off (2026-12-06):** `db_datareader` and `db_datawriter` let the CI identity read and change every table, including residents' personal data, which is more than schema migrations need (`db_ddladmin` plus writes to `__EFMigrationsHistory`). It is kept because data migrations will need read and write access, and because the same app is already Contributor on `rg-zgloszenia-mvp`, which in practice lets it reassign the SQL server's Entra admin, so narrowing the database roles alone would add little. Revisit when the RBAC of the CI app is narrowed (sql-walking-skeleton review, F5).

## Logs and state

```bash
az containerapp logs show -n $APP -g $RG --tail 50 --format text           # app (add --follow to stream)
az containerapp logs show -n $APP -g $RG --type system --format json      # platform events (json only)
az containerapp revision list -n $APP -g $RG -o table
az containerapp exec -n $APP -g $RG                                       # shell in the container (regular aspnet image)
```

- Log Analytics `log-zgloszenia-mvp`: 30-day retention, 0.5 GB/day cap.
- Probes on `/health` (reference copy: `infra/azure/containerapp.probes.yaml`): Startup with a 10 s timeout, period 3 s, 10 failures; Readiness with a 10 s timeout, period 10 s, 3 failures. Both timeouts sit above the 8 s limit of the database check in `/health`, and the first Entra token plus the connection to swedencentral can take 5–10 s. Check the live values with `az containerapp show -n $APP -g $RG --query "properties.template.containers[0].probes"`.
- The expected warning `Failed to determine the https port for redirect` is harmless (TLS ends at the ingress).

## Secrets and startup accounts

Every secret value lives only as a Container Apps secret and reaches the app through an environment variable with `secretref:`. Nothing is in `appsettings*.json` or in the repo.

| Secret | Environment variable | Purpose |
| --- | --- | --- |
| `sql-conn` | `ConnectionStrings__Default` | Azure SQL connection string (managed identity, no password) |
| `jwt-signing-key` | `Jwt__SigningKey` | HS256 key for access tokens, at least 32 characters; without it the API doesn't start (`ValidateOnStart`) |
| `seed-password-N` | `SeedAccounts__N__Password` | password of startup account `N`; the other fields `SeedAccounts__N__Email`, `__DisplayName`, `__Role` are plain environment variables |

Adding, changing and removing secrets is a human-approved action (see [Human-only actions](#human-only-actions)). An agent prepares the commands and runs them only after the user approves each one.

### Order: secrets before the merge

A change that needs a new secret or variable (like `Jwt__SigningKey` in S-01) gets it on the running app **before** its PR is merged to `main`. The old image ignores keys it doesn't know. If the new image goes live without the key, its revision doesn't start, the smoke test fails, and `deploy.yml` rolls the image back: production stays up, but the deploy is red. The migration that already ran stays in the database, which is safe because migrations are additive.

Container Apps doesn't push a changed secret value into running revisions. A new secret only works once a variable references it (`az containerapp update --set-env-vars …`, which creates a revision); a changed value needs a new revision or `az containerapp revision restart -n $APP -g $RG --revision <name>`.

### JWT signing key

```bash
source infra/azure/env.sh
# generated in place and never printed; -o none keeps the app JSON out of the terminal
az containerapp secret set -n $APP -g $RG --secrets jwt-signing-key="$(openssl rand -base64 48)" -o none
az containerapp update -n $APP -g $RG --set-env-vars Jwt__SigningKey=secretref:jwt-signing-key -o none
```

- **Rotation** (needs approval): the same `secret set` with a new value, then a revision restart. It invalidates only access tokens (15 min). Signed-in users stay signed in, because the client refreshes silently with its refresh token, which is stored in the database as a hash and doesn't depend on the key.
- **Ending every session** means revoking the refresh tokens in the database (`UPDATE [identity].RefreshTokens SET RevokedAt = SYSUTCDATETIME() WHERE RevokedAt IS NULL`), a human-approved data change. Rotating the key alone doesn't do it.

### Startup accounts

`AccountSeeder` runs in the background at every API start (with scale-to-zero, every cold start). It creates only accounts whose e-mail doesn't exist yet and never changes the password, role or name of an existing one. It logs entries by index and role, never e-mails or passwords. An empty `SeedAccounts` list doesn't touch the database.

1. The user enters each password in **a separate terminal**, not in Claude Code (the `!` prefix records the whole command line in the conversation). `read -s` keeps the password out of both the screen and the shell history:

   ```bash
   source infra/azure/env.sh
   read -s PW && az containerapp secret set -n $APP -g $RG --secrets seed-password-0="$PW" -o none; unset PW
   ```

   Repeat for `seed-password-1`, … The password must meet the Identity policy (min. 6 characters, upper- and lower-case letter, digit, non-alphanumeric character); otherwise the seeder logs the error code and skips the account.

2. The variables, after every referenced secret exists (an update that references a missing secret fails):

   ```bash
   az containerapp update -n $APP -g $RG -o none --set-env-vars \
     SeedAccounts__0__Email=<e-mail> SeedAccounts__0__DisplayName="<name>" SeedAccounts__0__Role=Manager SeedAccounts__0__Password=secretref:seed-password-0 \
     SeedAccounts__1__Email=<e-mail> SeedAccounts__1__DisplayName="<name>" SeedAccounts__1__Role=Staff SeedAccounts__1__Password=secretref:seed-password-1
   ```

   Roles: `Resident`, `Staff`, `Manager` (`Contracts/Auth/AppRoles`). An unknown role is logged and skipped.

3. Check after the deploy: `az containerapp logs show -n $APP -g $RG --tail 100 --format text | grep -i "seed account"` shows `Seed account N (Role) created.` per new account (then `… already exists; skipped.` on later starts) and no e-mail or password.

**Retiring the password secrets** once the accounts exist (the seeder would only skip them anyway). The order matters, because a revision that still references a removed secret fails:

1. Remove the variables: `az containerapp update -n $APP -g $RG -o none --remove-env-vars SeedAccounts__0__Email SeedAccounts__0__DisplayName SeedAccounts__0__Role SeedAccounts__0__Password …` (all `SeedAccounts__*`).
2. Wait until the new revision is `Healthy` and the old one is deactivated: `az containerapp revision list -n $APP -g $RG -o table`.
3. Remove the secrets: `az containerapp secret remove -n $APP -g $RG --secret-names seed-password-0 seed-password-1 …`.

Deleting secrets is a human-only action. Until S-10 (account creation in the app) lands, new accounts can be added the same way: a new index `N`, its secret, its variables.

## Tripwires

- **`maxReplicas > 1` needs session affinity** (or Azure SignalR Service) **in the same PR** (CLAUDE.md). Keep `maxReplicas=1` for the MVP.
- **Keep EF migrations additive.** A rollback runs the old code against the new schema. Drop or rename a column only with a human-approved expand/contract split.
- An unchanged image tag creates no new revision, so always deploy with a SHA tag.
- The first request after scale-to-zero can take 10–50 s.
- OIDC: the job presents the subject `repo:msdevpl@128752254/10xDevs4@1472444586:environment:production`. Both credentials (`gh-production`, `gh-production-ids`) exist on the Entra app `gh-zgloszenia-deploy-mvp`.

## Human-only actions

Infra shape (replicas, ingress, SKU), RBAC and identity changes, secret rotation, budget changes, destructive migrations and deleting anything.
