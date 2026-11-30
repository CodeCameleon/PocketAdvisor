#!/usr/bin/env bash
# Installs a pinned Trivy release on a Linux x86-64 GitHub Actions runner.
#
# The archive is only unpacked if its SHA-256 matches the value recorded below.
# The expected digest lives in the repository, not next to the download, so a
# replaced release asset cannot bring its own matching checksum. To update Trivy,
# change both TRIVY_VERSION and TRIVY_SHA256 (from trivy_<version>_checksums.txt
# of the release) in the same commit.
set -euo pipefail

TRIVY_VERSION="0.76.2"
TRIVY_SHA256="bc0fc726e017b8927a62b2d3531d7a84ee01769daf5c99ed866dced54089fdbf"

archive="trivy_${TRIVY_VERSION}_Linux-64bit.tar.gz"
install_dir="${RUNNER_TEMP:?RUNNER_TEMP is not set}/trivy-${TRIVY_VERSION}"

mkdir -p "${install_dir}"
curl --fail --silent --show-error --location --retry 3 \
  --output "${install_dir}/${archive}" \
  "https://github.com/aquasecurity/trivy/releases/download/v${TRIVY_VERSION}/${archive}"

echo "${TRIVY_SHA256}  ${install_dir}/${archive}" | sha256sum --check --strict -

tar --extract --gzip --file "${install_dir}/${archive}" --directory "${install_dir}" trivy
rm "${install_dir}/${archive}"

echo "${install_dir}" >> "${GITHUB_PATH:?GITHUB_PATH is not set}"
"${install_dir}/trivy" --version
