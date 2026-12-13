#!/usr/bin/env bash
# Verifies the archives of the candidate images in dist/ and loads them into Docker.
#
# Usage: bash .github/scripts/load-candidate-images.sh
#
# The expected identity of each archive comes from the outputs of the build job, passed in
# EXPECTED_API_SHA256, EXPECTED_API_IMAGE_ID, EXPECTED_WEB_SHA256 and EXPECTED_WEB_IMAGE_ID,
# not from the artifact itself. So a cluster that runs the loaded images runs exactly the
# images that were built (and scanned and tested by the other jobs).
set -euo pipefail

(cd dist && sha256sum --check --strict SHA256SUMS)

check_and_load() {
  local image="$1" expected_sha256="$2" expected_id="$3" actual_sha256 image_id
  actual_sha256="$(sha256sum "dist/${image}.tar" | cut --delimiter=' ' --fields=1)"
  image_id="$(bash .github/scripts/image-config-digest.sh "dist/${image}.tar")"
  if [ -z "${expected_sha256}" ] || [ "${actual_sha256}" != "${expected_sha256}" ] \
    || [ -z "${expected_id}" ] || [ "${image_id}" != "${expected_id}" ]; then
    echo "dist/${image}.tar is not the archive the build job reported." >&2
    exit 1
  fi
  docker image load --input "dist/${image}.tar"
}

check_and_load pocketadvisor-api "${EXPECTED_API_SHA256:-}" "${EXPECTED_API_IMAGE_ID:-}"
check_and_load pocketadvisor-web "${EXPECTED_WEB_SHA256:-}" "${EXPECTED_WEB_IMAGE_ID:-}"
