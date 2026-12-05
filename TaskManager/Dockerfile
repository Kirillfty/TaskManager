# syntax=docker/dockerfile:1

# ── Этап сборки ─────────────────────────────────────────────────────────
# Контекст сборки — корень репозитория (см. docker-compose.yml: build.context: .)
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

# Сначала копируем только .csproj — слой с restore кешируется, пока не меняются зависимости
COPY TaskManager/TaskManager.csproj TaskManager/
RUN dotnet restore TaskManager/TaskManager.csproj

COPY TaskManager/ TaskManager/
RUN dotnet publish TaskManager/TaskManager.csproj \
        -c $BUILD_CONFIGURATION \
        -o /app/publish \
        /p:UseAppHost=false

# ── Этап запуска ────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final

# curl нужен для HEALTHCHECK (в образе aspnet его нет)
RUN apt-get update \
 && apt-get install -y --no-install-recommends curl \
 && rm -rf /var/lib/apt/lists/*

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_RUNNING_IN_CONTAINER=true \
    DOTNET_NOLOGO=1 \
    DOTNET_CLI_TELEMETRY_OPTOUT=1

# Стандартный non-root пользователь из образа aspnet:9.0
USER $APP_UID
WORKDIR /app

COPY --from=build --chown=$APP_UID:$APP_UID /app/publish .

EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=5 \
    CMD curl -fsS http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "TaskManager.dll"]
