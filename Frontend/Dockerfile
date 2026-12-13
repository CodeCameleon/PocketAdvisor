# syntax=docker/dockerfile:1

# -----------------------------------------------------------------------------
# Build stage: installs the dependencies and builds the Angular application.
# The output is static HTML, JavaScript and CSS, which does not depend on the
# CPU architecture, so this stage always runs natively on the build machine.
# -----------------------------------------------------------------------------
FROM --platform=$BUILDPLATFORM node:26-alpine@sha256:86e5f875d14818ce8131f24a3e8936c20694140045b8f03b645e60534852424e AS build
WORKDIR /src

COPY package.json package-lock.json ./
RUN --mount=type=cache,target=/root/.npm \
    npm ci --no-audit --no-fund

ARG BUILD_CONFIGURATION=production
COPY . .
RUN npx ng build --configuration $BUILD_CONFIGURATION

# -----------------------------------------------------------------------------
# Runtime stage: only nginx and the built static files.
# Node.js, node_modules and the source code are left behind.
# -----------------------------------------------------------------------------
FROM nginx/nginx-unprivileged:1.31-alpine-slim@sha256:bbe2a77dfa00129a3a321f4589d1c2c21d5ffb4be1d7912cca6a596e9357c957 AS runtime

ARG APP_VERSION=development
LABEL org.opencontainers.image.title="PocketAdvisor Web" \
      org.opencontainers.image.version=$APP_VERSION \
      org.opencontainers.image.source="https://github.com/CodeCameleon/PocketAdvisor"
ENV APP_VERSION=$APP_VERSION

# The base image can lag behind the security fixes of Alpine, so every installed package
# is upgraded to its newest release in the Alpine repository. This picks up fixes such as
# CVE-2026-124709 (OpenSSL, fixed in 3.5.9-r2) and CVE-2026-140044 (BusyBox, fixed in
# 1.37.0-r32) as soon as Alpine publishes them, without waiting for a new base image.
# The upgrade needs root, then the image switches back to the unprivileged user (UID 101)
# of the base image.
# The runtime directory receives config.js at start-up, so it belongs to that user as well.
USER root
RUN apk upgrade --no-cache \
 && install -d -o 101 -g 101 /usr/share/nginx/runtime
USER 101

# The API URL is not part of the image: the start-up script renders the server configuration
# and config.js from the API_URL environment variable (see nginx/40-pocketadvisor-runtime-config.sh),
# so the same image runs in every environment.
COPY nginx/default.conf.template /etc/nginx/pocketadvisor/default.conf.template
COPY --chmod=755 nginx/40-pocketadvisor-runtime-config.sh /docker-entrypoint.d/40-pocketadvisor-runtime-config.sh
COPY --from=build /src/dist/PocketAdvisor.Client/browser /usr/share/nginx/html

EXPOSE 8080
