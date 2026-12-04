# Shared names for the Azure deployment. Committed, no secrets. Usage: source infra/azure/env.sh
# The -mvp suffix keeps the plain names free for a later production setup (2026-12-04, user).
# Decisions: context/changes/deployment/deployment-plan.md (subscription switch, SQL in Sweden Central).

SUBSCRIPTION=382fa46d-aba8-43dd-8dd7-c3f447db7f97   # Visual Studio Professional

RG=rg-zgloszenia-mvp
LOC=polandcentral        # API, Container Apps environment, Log Analytics
SWA_LOC=eastus2          # SWA isn't offered in polandcentral, and westeurope refuses new customers (RequestDisallowedByAzure)
SQL_LOC=swedencentral    # this subscription can't create SQL servers in polandcentral

LAW=log-zgloszenia-mvp
CAE=cae-zgloszenia-mvp
APP=ca-zgloszenia-api-mvp
SQL=sql-zgloszenia-mvp-qkxd  # globally unique DNS name
DB=sqldb-zgloszenia-mvp
SWA=swa-zgloszenia-mvp

IMAGE=ghcr.io/msdevpl/zgloszenia-api   # must be lowercase
GH_REPO=msdevpl/10xDevs4
CI_APP=gh-zgloszenia-deploy-mvp
