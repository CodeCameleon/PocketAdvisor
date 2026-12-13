# Shared settings of the deploy scripts. Sourced, not executed.
#
# The scripts run in bash: on Linux and macOS, and on Windows in Git Bash,
# with docker, kind, kubectl and helm on the PATH.

set -euo pipefail

# The repository root, so the scripts work from any directory.
REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"

# The Kind cluster and the kubectl context it creates. Every kubectl and helm command
# names the context explicitly, so a script never acts on whatever cluster the current
# context happens to point to.
CLUSTER_NAME="${CLUSTER_NAME:-pocketadvisor}"
KUBE_CONTEXT="${KUBE_CONTEXT:-kind-${CLUSTER_NAME}}"

RELEASE_NAME=pocketadvisor
CHART_DIR="${REPO_ROOT}/deploy/charts/pocketadvisor"

# Validates the environment name and sets NAMESPACE and VALUES_FILE for it.
select_environment() {
  local environment="${1:-}"
  if [ -z "${environment}" ] || [ ! -f "${REPO_ROOT}/deploy/environments/${environment}/values.yaml" ]; then
    echo "Unknown environment '${environment}'. Known: $(ls "${REPO_ROOT}/deploy/environments" | tr '\n' ' ')" >&2
    exit 2
  fi
  NAMESPACE="pocketadvisor-${environment}"
  VALUES_FILE="${REPO_ROOT}/deploy/environments/${environment}/values.yaml"
}

# Stops with a clear message if a command the script needs is not on the PATH.
require_tools() {
  local missing=()
  for tool in "$@"; do
    command -v "${tool}" > /dev/null 2>&1 || missing+=("${tool}")
  done
  if [ "${#missing[@]}" -gt 0 ]; then
    echo "Missing on the PATH: ${missing[*]}. See the prerequisites in README.md (section 6 needs kind, kubectl and helm)." >&2
    exit 1
  fi
}

# Base64 of a file or of stdin, on one line, the same way on GNU, BusyBox and macOS.
base64_one_line() {
  base64 "$@" | tr -d '\n'
}

# SHA-256 of a file in the format of sha256sum ("<digest>  <name>"), on Linux, macOS and Git Bash.
sha256_file() {
  if command -v sha256sum > /dev/null 2>&1; then
    sha256sum "$1"
  else
    shasum -a 256 "$1"
  fi
}

# Checks the files listed in a file that sha256_file wrote. Fails on any mismatch.
sha256_check() {
  if command -v sha256sum > /dev/null 2>&1; then
    sha256sum --check --strict "$1"
  else
    shasum -a 256 --check "$1"
  fi
}
