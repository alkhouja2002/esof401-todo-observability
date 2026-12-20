# syntax=docker/dockerfile:1

# ---- Build stage: the SDK image compiles and publishes the app ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore in its own layer: Docker reuses it from cache until a project file changes.
COPY Directory.Build.props ./
COPY src/TodoApi/TodoApi.csproj src/TodoApi/
RUN dotnet restore src/TodoApi/TodoApi.csproj

COPY src/TodoApi/ src/TodoApi/
RUN dotnet publish src/TodoApi/TodoApi.csproj --configuration Release --no-restore --output /app -p:UseAppHost=false

# ---- Runtime stage: only the ASP.NET runtime and the published files ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app

# curl is only needed by the HEALTHCHECK below.
RUN apt-get update \
    && apt-get install --yes --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app .

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

# Docker reports the container as "healthy" only while /health answers with HTTP 200.
HEALTHCHECK --interval=10s --timeout=3s --start-period=10s --retries=3 \
    CMD curl --fail --silent http://localhost:8080/health > /dev/null || exit 1

# Run as the non-root "app" user that the official .NET images provide.
USER $APP_UID

ENTRYPOINT ["dotnet", "TodoApi.dll"]
