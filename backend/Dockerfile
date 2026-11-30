# syntax=docker/dockerfile:1
# Build context = repo root:  docker build -f backend/Dockerfile .
# seed/ sengaja TIDAK disalin: data asli tidak boleh masuk image; di-mount saat perintah seed.
FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:de4fe90a98845d75910b9769662465c84de1a934665c431279d1382b2bddc02b AS build
WORKDIR /src

# Restore layer: hanya manifest, jadi ter-cache sampai ada package/project yang berubah.
COPY backend/global.json backend/Directory.Build.props backend/Directory.Packages.props backend/.editorconfig ./
COPY backend/src/Planner.Domain/Planner.Domain.csproj src/Planner.Domain/
COPY backend/src/Planner.Application/Planner.Application.csproj src/Planner.Application/
COPY backend/src/Planner.Infrastructure/Planner.Infrastructure.csproj src/Planner.Infrastructure/
COPY backend/src/Planner.Api/Planner.Api.csproj src/Planner.Api/
RUN dotnet restore src/Planner.Api/Planner.Api.csproj

COPY backend/src/ src/
# .editorconfig membawa severity analyzer, jadi warnings-as-errors berlaku juga di container.
RUN dotnet publish src/Planner.Api/Planner.Api.csproj -c Release -o /out --no-restore -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0@sha256:ca396ece3f2a2e62c7a03f1d7d710b8bc7e8c9dea5597d091178d9f5bfca13f0 AS runtime
# curl dipakai HEALTHCHECK; image aspnet tidak membawanya.
# hadolint ignore=DL3008
RUN apt-get update \
 && apt-get install -y --no-install-recommends curl tzdata \
 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build --chown=app:app /out ./

ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_gcServer=0 \
    DOTNET_EnableDiagnostics=0
USER app
EXPOSE 8080
HEALTHCHECK --interval=15s --timeout=5s --start-period=60s --retries=5 \
  CMD curl -fsS http://localhost:8080/health || exit 1
ENTRYPOINT ["dotnet", "Planner.Api.dll"]
