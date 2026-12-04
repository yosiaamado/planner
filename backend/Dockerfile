# syntax=docker/dockerfile:1
# Build context = repo root:  docker build -f backend/Dockerfile .
# seed/ sengaja TIDAK disalin: data asli tidak boleh masuk image; di-mount saat perintah seed.
FROM mcr.microsoft.com/dotnet/sdk:11.0@sha256:2794448a07118a6eaf00f29ab5d2bf44928517ce5ff86505a63a69230374f599 AS build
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

FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:de0ee358cdd672f7017a003bed21e9ac9ed48a27c922a59b18175b6e82fa7fee AS runtime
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
