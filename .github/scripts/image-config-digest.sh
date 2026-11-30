#!/usr/bin/env bash
# Prints the image ID (sha256:<hex> of the image configuration) of a single
# image saved with 'docker image save'.
#
# The ID is read from the archive itself, not from the local Docker daemon, so
# the job that only has the downloaded archive gets the same value as the build
# job. The configuration blob is hashed again to prove that the ID really belongs
# to the bytes in the archive. Both the classic and the OCI layout of
# 'docker image save' are supported.
set -euo pipefail

if [ "$#" -ne 1 ]; then
  echo "Usage: $0 <image.tar>" >&2
  exit 2
fi
archive="$1"

manifest="$(tar --extract --to-stdout --file "${archive}" manifest.json)"
if [ "$(jq 'length' <<< "${manifest}")" != "1" ]; then
  echo "${archive} must contain exactly one image." >&2
  exit 1
fi

config_path="$(jq --raw-output '.[0].Config' <<< "${manifest}")"
config_hex="$(basename "${config_path}" .json)"
if [[ ! "${config_hex}" =~ ^[0-9a-f]{64}$ ]]; then
  echo "Unexpected configuration path in ${archive}: ${config_path}" >&2
  exit 1
fi

actual_hex="$(tar --extract --to-stdout --file "${archive}" "${config_path}" | sha256sum | cut --delimiter=' ' --fields=1)"
if [ "${actual_hex}" != "${config_hex}" ]; then
  echo "The configuration of ${archive} does not match its name (${actual_hex} != ${config_hex})." >&2
  exit 1
fi

echo "sha256:${config_hex}"
