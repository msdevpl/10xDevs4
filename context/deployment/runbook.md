# Runbook: Zgłoszenia Wspólnoty on Azure (MVP)

Resource names come from `infra/azure/env.sh` (`source infra/azure/env.sh`; in zsh write `${VAR}` before a colon).
The tracker with the history is `context/changes/deployment/deployment-plan.md`.

## Deploy

- Push or merge to `main` runs `.github/workflows/deploy.yml`: test → image → deploy API → deploy client.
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

## Logs and state

```bash
az containerapp logs show -n $APP -g $RG --tail 50 --format text           # app (add --follow to stream)
az containerapp logs show -n $APP -g $RG --type system --format json      # platform events (json only)
az containerapp revision list -n $APP -g $RG -o table
az containerapp exec -n $APP -g $RG                                       # shell in the container (regular aspnet image)
```

- Log Analytics `log-zgloszenia-mvp`: 30-day retention, 0.5 GB/day cap.
- The expected warning `Failed to determine the https port for redirect` is harmless (TLS ends at the ingress).

## Tripwires

- **`maxReplicas > 1` needs session affinity** (or Azure SignalR Service) **in the same PR** (CLAUDE.md). Keep `maxReplicas=1` for the MVP.
- **Keep EF migrations additive.** A rollback runs the old code against the new schema. Drop or rename a column only with a human-approved expand/contract split.
- A browser tab holding a SignalR WebSocket keeps one replica running. That costs about $10–15/month if a tab is open 24/7; `minReplicas=1` is a 🤝 decision.
- An unchanged image tag creates no new revision, so always deploy with a SHA tag.
- The first request after scale-to-zero can take 10–50 s.
- OIDC: the job presents the subject `repo:msdevpl@128752254/10xDevs4@1472444586:environment:production`. Both credentials (`gh-production`, `gh-production-ids`) exist on the Entra app `gh-zgloszenia-deploy-mvp`.

## Human-only actions

Infra shape (replicas, ingress, SKU), RBAC and identity changes, secret rotation, budget changes, destructive migrations and deleting anything.
