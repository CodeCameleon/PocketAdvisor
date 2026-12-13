#!/usr/bin/env bash
# Loads the locally built API and web images of a version into the Kind cluster.
#
# Usage: deploy/scripts/load-images.sh [version]
#
# Without a version, APP_VERSION of the repository's .env is used, the same tag that
# docker compose build gives the images.
#
# The images come from docker compose build (APP_VERSION in .env) or docker build, tagged
# pocketadvisor-api:<version> and pocketadvisor-web:<version>. The node of a Kind cluster has
# its own image store, separate from Docker's, so an image has to be loaded before a pod can
# use it. The environments use pullPolicy Never, so a missing image fails with ErrImageNeverPull
# instead of a pull attempt from Docker Hub.
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"

require_tools docker kind

version="${1:-}"
if [ -z "${version}" ] && [ -f "${REPO_ROOT}/.env" ]; then
  version="$(sed -n 's/^APP_VERSION=//p' "${REPO_ROOT}/.env" | tr -d '\r' | tail -n 1)"
fi
: "${version:?Usage: load-images.sh <version> (or set APP_VERSION in .env)}"

for image in pocketadvisor-api pocketadvisor-web; do
  if ! docker image inspect --format "${image}:${version} {{.Id}}" "${image}:${version}" 2> /dev/null; then
    echo "${image}:${version} does not exist locally. Build it first (docker compose build api web" \
      "with APP_VERSION=${version} in .env). Local tags: $(docker image ls --format '{{.Tag}}' "${image}" | tr '\n' ' ')" >&2
    exit 1
  fi
done

kind load docker-image --name "${CLUSTER_NAME}" "pocketadvisor-api:${version}" "pocketadvisor-web:${version}"
