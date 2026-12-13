# syntax=docker/dockerfile:1

# -----------------------------------------------------------------------------
# Build stage: compiles and publishes the application with the .NET SDK.
# It runs on the platform of the build machine and cross-compiles for the target architecture.
# -----------------------------------------------------------------------------
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0@sha256:6a14ece77c00a311b43289dd63ba7ae5aec70242374648fb9c32e629a1434f7d AS build
ARG TARGETARCH
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY nuget.config Directory.Build.props Directory.Packages.props ./
COPY PocketAdvisor.DbContexts/PocketAdvisor.DbContexts.csproj PocketAdvisor.DbContexts/
COPY PocketAdvisor.Entities/PocketAdvisor.Entities.csproj PocketAdvisor.Entities/
COPY PocketAdvisor.Enums/PocketAdvisor.Enums.csproj PocketAdvisor.Enums/
COPY PocketAdvisor.Repositories/PocketAdvisor.Repositories.csproj PocketAdvisor.Repositories/
COPY PocketAdvisor.Requests/PocketAdvisor.Requests.csproj PocketAdvisor.Requests/
COPY PocketAdvisor.Responses/PocketAdvisor.Responses.csproj PocketAdvisor.Responses/
COPY PocketAdvisor.Services/PocketAdvisor.Services.csproj PocketAdvisor.Services/
COPY PocketAdvisor.WebApplication/PocketAdvisor.WebApplication.csproj PocketAdvisor.WebApplication/
RUN dotnet restore PocketAdvisor.WebApplication/PocketAdvisor.WebApplication.csproj -a $TARGETARCH

ARG APP_VERSION=development
COPY . .
RUN dotnet publish PocketAdvisor.WebApplication/PocketAdvisor.WebApplication.csproj \
        -a $TARGETARCH \
        -c $BUILD_CONFIGURATION \
        --no-restore \
        -o /app/publish \
        -p:UseAppHost=false \
        -p:InformationalVersion=$APP_VERSION

# -----------------------------------------------------------------------------
# Runtime stage: only the ASP.NET Core runtime and the published output.
# The SDK, the source code and the intermediate build files are left behind.
# -----------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:11.0@sha256:ec42ae2b180bd5ac1bb71d9aa746edacde13428a75ebc4d859917742a63edc30 AS runtime

ARG APP_VERSION=development
LABEL org.opencontainers.image.title="PocketAdvisor API" \
      org.opencontainers.image.version=$APP_VERSION \
      org.opencontainers.image.source="https://github.com/CodeCameleon/PocketAdvisor"
# 8080 serves the API and the health checks, 9464 only the Prometheus metrics (Telemetry:MetricsPort),
# so the metrics can stay inside the container network while the API port is published.
ENV APP_VERSION=$APP_VERSION \
    ASPNETCORE_HTTP_PORTS="8080;9464"

# Upgrade every package of the base image to its newest release in the Ubuntu
# repository, the same way the frontend image runs apk upgrade. This picks up fixes
# such as CVE-2026-136270 (glibc, fixed in 2.43-2ubuntu2.8) as soon as Ubuntu
# publishes them, without waiting for a rebuilt aspnet:11.0 image. No new packages
# are installed, and the apt lists are removed so they do not end up in the layer.
RUN apt-get update \
    && apt-get upgrade -y \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app/publish .

USER $APP_UID
EXPOSE 8080 9464

ENTRYPOINT ["dotnet", "PocketAdvisor.WebApplication.dll"]
