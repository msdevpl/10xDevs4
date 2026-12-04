#!/usr/bin/env bash
# Phase 2: provision the Azure resources. Re-runnable: each step checks before it creates.
# Usage: bash infra/azure/provision.sh
# Prerequisites: az login, Owner on $SUBSCRIPTION, providers registered (Phase 0).
set -euo pipefail

source "$(dirname "$0")/env.sh"
az account set -s "$SUBSCRIPTION"

exists() { "$@" --only-show-errors -o none 2>/dev/null; }
step() { printf '\n== %s\n' "$*"; }

step "Resource group $RG ($LOC)"
exists az group show -n "$RG" ||
  az group create -n "$RG" -l "$LOC" -o none

step "Log Analytics $LAW (30-day retention, 0.5 GB/day cap)"
# Created explicitly: otherwise the Container Apps environment creates an uncapped workspace.
exists az monitor log-analytics workspace show -g "$RG" -n "$LAW" ||
  az monitor log-analytics workspace create -g "$RG" -n "$LAW" -l "$LOC" \
    --retention-time 30 --quota 0.5 -o none

step "Container Apps environment $CAE (Consumption)"
if ! exists az containerapp env show -g "$RG" -n "$CAE"; then
  LAW_ID=$(az monitor log-analytics workspace show -g "$RG" -n "$LAW" --query customerId -o tsv)
  LAW_KEY=$(az monitor log-analytics workspace get-shared-keys -g "$RG" -n "$LAW" --query primarySharedKey -o tsv)
  az containerapp env create -n "$CAE" -g "$RG" -l "$LOC" \
    --logs-workspace-id "$LAW_ID" --logs-workspace-key "$LAW_KEY" -o none
fi

step "Azure SQL server $SQL ($SQL_LOC, Entra-only auth)"
if ! exists az sql server show -g "$RG" -n "$SQL"; then
  ADMIN_UPN=$(az ad signed-in-user show --query userPrincipalName -o tsv)
  ADMIN_OID=$(az ad signed-in-user show --query id -o tsv)
  az sql server create -n "$SQL" -g "$RG" -l "$SQL_LOC" \
    --enable-ad-only-auth \
    --external-admin-principal-type User \
    --external-admin-name "$ADMIN_UPN" \
    --external-admin-sid "$ADMIN_OID" \
    --minimal-tls-version 1.2 -o none
fi

step "Database $DB (Basic, local backup redundancy)"
exists az sql db show -g "$RG" -s "$SQL" -n "$DB" ||
  az sql db create -g "$RG" -s "$SQL" -n "$DB" \
    --service-objective Basic --backup-storage-redundancy Local -o none

step "Firewall: allow Azure services (auth is Entra-only, so a token for this tenant is still required)"
exists az sql server firewall-rule show -g "$RG" -s "$SQL" -n AllowAzureServices ||
  az sql server firewall-rule create -g "$RG" -s "$SQL" -n AllowAzureServices \
    --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0 -o none

step "Firewall: temporary rule for this machine (remove after Phase 4)"
MY_IP=$(curl -s https://ifconfig.me)
DEV_RULE="dev-$(date +%Y%m%d)"
exists az sql server firewall-rule show -g "$RG" -s "$SQL" -n "$DEV_RULE" ||
  az sql server firewall-rule create -g "$RG" -s "$SQL" -n "$DEV_RULE" \
    --start-ip-address "$MY_IP" --end-ip-address "$MY_IP" -o none

step "Static Web App $SWA ($SWA_LOC, Free)"
# No --source: Azure must not commit its own workflow to the repo.
exists az staticwebapp show -g "$RG" -n "$SWA" ||
  az staticwebapp create -n "$SWA" -g "$RG" -l "$SWA_LOC" --sku Free -o none

step "Summary"
az resource list -g "$RG" --query "[].{name:name,type:type,location:location}" -o table
echo "SWA_HOST=$(az staticwebapp show -g "$RG" -n "$SWA" --query defaultHostname -o tsv)"
echo "LAW quota (GB/day): $(az monitor log-analytics workspace show -g "$RG" -n "$LAW" --query workspaceCapping.dailyQuotaGb -o tsv)"
