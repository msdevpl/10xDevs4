# Lessons Learned

> Append-only register of recurring rules and patterns. Re-read at start by /10x-frame, /10x-research, /10x-plan, /10x-plan-review, /10x-implement, /10x-impl-review.

## Floating SQL Server image tag in compose and tests

- **Context**: docker-compose.yml:6; tests/ZgloszeniaWspolnoty.Api.IntegrationTests/ApiFactory.cs:17
- **Problem**: `mcr.microsoft.com/mssql/server:2022-latest` floats: a new cumulative update can change test behaviour or break `/opt/mssql-tools18` (used by the compose healthcheck) with no commit in the repo.
- **Rule**: Pin container images to an explicit version tag (for SQL Server a CU tag such as `2022-CU<n>-ubuntu-22.04`), use the same tag in docker-compose and Testcontainers, and bump it deliberately in its own commit.
- **Applies to**: docker-compose.yml, Testcontainers images in tests, Dockerfile base images, image references in GitHub Actions workflows.
