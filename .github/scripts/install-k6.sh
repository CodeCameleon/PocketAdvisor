#!/usr/bin/env bash
# Installs a pinned k6 release on a Linux x86-64 GitHub Actions runner.
#
# The archive is only unpacked if its SHA-256 matches the value recorded below. The expected
# digest lives in the repository, not next to the download, so a replaced release asset cannot
# bring its own matching checksum (the same rule as install-trivy.sh). To update k6, change both
# K6_VERSION and K6_SHA256 (the linux-amd64 line of k6-v<version>-checksums.txt of the release)
# in the same commit.
set -euo pipefail

K6_VERSION="2.4.0"
K6_SHA256="5a5ecf23529ccf93135bc7e5b0c1cd5126ecf5f2672e22eed1556a0ab74abb87"

if ! [[ "${K6_SHA256}" =~ ^[0-9a-f]{64}$ ]]; then
  echo "K6_SHA256 in $0 is not a SHA-256 digest. Record the checksum of the release first." >&2
  exit 1
fi

name="k6-v${K6_VERSION}-linux-amd64"
archive="${name}.tar.gz"
install_dir="${RUNNER_TEMP:?RUNNER_TEMP is not set}/k6-${K6_VERSION}"

mkdir -p "${install_dir}"
curl --fail --silent --show-error --location --retry 3 \
  --output "${install_dir}/${archive}" \
  "https://github.com/grafana/k6/releases/download/v${K6_VERSION}/${archive}"

echo "${K6_SHA256}  ${install_dir}/${archive}" | sha256sum --check --strict -

tar --extract --gzip --file "${install_dir}/${archive}" --directory "${install_dir}" --strip-components 1 "${name}/k6"
rm "${install_dir}/${archive}"

echo "${install_dir}" >> "${GITHUB_PATH:?GITHUB_PATH is not set}"
"${install_dir}/k6" version
