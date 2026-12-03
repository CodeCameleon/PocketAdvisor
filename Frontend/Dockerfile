# syntax=docker/dockerfile:1

# -----------------------------------------------------------------------------
# Build stage: installs the dependencies and builds the Angular application.
# The output is static HTML, JavaScript and CSS, which does not depend on the
# CPU architecture, so this stage always runs natively on the build machine.
# -----------------------------------------------------------------------------
FROM --platform=$BUILDPLATFORM node:26-alpine AS build
WORKDIR /src

COPY package.json package-lock.json ./
RUN --mount=type=cache,target=/root/.npm \
    npm ci --no-audit --no-fund

ARG BUILD_CONFIGURATION=production
COPY . .
RUN npx ng build --configuration $BUILD_CONFIGURATION \
 && node --no-warnings nginx/render-config.mjs $BUILD_CONFIGURATION /src/default.conf

# -----------------------------------------------------------------------------
# Runtime stage: only nginx and the built static files.
# Node.js, node_modules and the source code are left behind.
# -----------------------------------------------------------------------------
FROM nginx/nginx-unprivileged:1.31-alpine-slim AS runtime

ARG APP_VERSION=development
LABEL org.opencontainers.image.title="PocketAdvisor Web" \
      org.opencontainers.image.version=$APP_VERSION \
      org.opencontainers.image.source="https://github.com/CodeCameleon/PocketAdvisor"
ENV APP_VERSION=$APP_VERSION

# The base image can lag behind the security fixes of Alpine, so the OpenSSL libraries
# are upgraded to the newest release in the Alpine repository. This is needed for
# CVE-2026-124709 (fixed in 3.5.9-r2) and can be removed once the base image ships the
# fix. The upgrade needs root, then the image switches back to the unprivileged user
# (UID 101) of the base image.
USER root
RUN apk upgrade --no-cache libcrypto3 libssl3
USER 101

# Rendered in the build stage with the API URL of the bundle (see nginx/render-config.mjs).
COPY --from=build /src/default.conf /etc/nginx/conf.d/default.conf
COPY --from=build /src/dist/PocketAdvisor.Client/browser /usr/share/nginx/html

EXPOSE 8080
