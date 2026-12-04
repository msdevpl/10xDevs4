# API image for Azure Container Apps (linux/amd64).
# Build from the repository root, because the build needs global.json and sibling projects:
#   docker build --platform linux/amd64 -f src/ZgloszeniaWspolnoty.Api/Dockerfile .

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, from project files only, so the restore layer is cached until a csproj changes.
COPY global.json ./
COPY src/ZgloszeniaWspolnoty.Api/ZgloszeniaWspolnoty.Api.csproj src/ZgloszeniaWspolnoty.Api/
COPY src/ZgloszeniaWspolnoty.Application/ZgloszeniaWspolnoty.Application.csproj src/ZgloszeniaWspolnoty.Application/
COPY src/ZgloszeniaWspolnoty.Infrastructure/ZgloszeniaWspolnoty.Infrastructure.csproj src/ZgloszeniaWspolnoty.Infrastructure/
COPY src/ZgloszeniaWspolnoty.Contracts/ZgloszeniaWspolnoty.Contracts.csproj src/ZgloszeniaWspolnoty.Contracts/
COPY src/ZgloszeniaWspolnoty.Domain/ZgloszeniaWspolnoty.Domain.csproj src/ZgloszeniaWspolnoty.Domain/
RUN dotnet restore src/ZgloszeniaWspolnoty.Api/ZgloszeniaWspolnoty.Api.csproj

COPY src/ src/
RUN dotnet publish src/ZgloszeniaWspolnoty.Api/ZgloszeniaWspolnoty.Api.csproj \
    -c Release -o /app --no-restore /p:UseAppHost=false

# Regular (not chiseled) runtime image, so `az containerapp exec` has a shell for debugging.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
LABEL org.opencontainers.image.source=https://github.com/msdevpl/10xDevs4
WORKDIR /app
COPY --from=build /app .

# TLS is terminated by the Container Apps ingress; the app listens on plain HTTP.
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID

ENTRYPOINT ["dotnet", "ZgloszeniaWspolnoty.Api.dll"]
