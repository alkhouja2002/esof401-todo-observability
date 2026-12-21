# Stage 1: build the app with the .NET SDK image
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first: Docker caches this layer and reuses it until the project file changes
COPY Directory.Build.props ./
COPY src/TodoApi/TodoApi.csproj src/TodoApi/
RUN dotnet restore src/TodoApi/TodoApi.csproj

COPY src/TodoApi/ src/TodoApi/
RUN dotnet publish src/TodoApi/TodoApi.csproj -c Release -o /app --no-restore

# Stage 2: run it on the smaller ASP.NET runtime image (no SDK, no source code)
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app

# curl is needed by the HEALTHCHECK below
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*

COPY --from=build /app .

# The .NET image listens on port 8080 by default
EXPOSE 8080

# Docker shows the container as "healthy" while /health answers
HEALTHCHECK --interval=10s --timeout=3s --retries=3 CMD curl -f http://localhost:8080/health || exit 1

# Run as the non-root user that comes with the .NET image
USER $APP_UID

ENTRYPOINT ["dotnet", "TodoApi.dll"]
