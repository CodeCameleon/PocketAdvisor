#!/usr/bin/env bash
# Installs a pinned OpenTofu release on a Linux x86-64 GitHub Actions runner.
#
# The archive is only unpacked if its SHA-256 matches the value recorded below.
# The expected digest lives in the repository, not next to the download, so a
# replaced release asset cannot bring its own matching checksum. To update OpenTofu,
# change TOFU_VERSION and TOFU_SHA256 (the linux_amd64.tar.gz line of
# tofu_<version>_SHA256SUMS of the release) in the same commit, together with
# required_version in deploy/opentofu/*/versions.tf.
set -euo pipefail

TOFU_VERSION="1.12.6"
TOFU_SHA256="50a6106fa4de523d09c87af85f3db1dd47535fc005727fdca6852146476b88ec"

archive="tofu_${TOFU_VERSION}_linux_amd64.tar.gz"

if ! [[ "${TOFU_SHA256}" =~ ^[0-9a-f]{64}$ ]] || [ "${TOFU_SHA256}" = "$(printf '0%.0s' {1..64})" ]; then
  echo "TOFU_SHA256 is not set to the reviewed checksum of ${archive} (see the comment at the top)." >&2
  exit 1
fi

install_dir="${RUNNER_TEMP:?RUNNER_TEMP is not set}/opentofu-${TOFU_VERSION}"

mkdir -p "${install_dir}"
curl --fail --silent --show-error --location --retry 3 \
  --output "${install_dir}/${archive}" \
  "https://github.com/opentofu/opentofu/releases/download/v${TOFU_VERSION}/${archive}"

echo "${TOFU_SHA256}  ${install_dir}/${archive}" | sha256sum --check --strict -

tar --extract --gzip --file "${install_dir}/${archive}" --directory "${install_dir}" tofu
rm "${install_dir}/${archive}"

echo "${install_dir}" >> "${GITHUB_PATH:?GITHUB_PATH is not set}"
"${install_dir}/tofu" version
