#!/usr/bin/env bash
# Runs the k6 load test (deploy/load/k6/api-load.js) against the API of an environment.
#
# Usage: deploy/scripts/load-test.sh <environment> [baseline|release|experiment]
#   deploy/scripts/load-test.sh dev                  (the reference run, gated by the SLOs)
#   RATE=20 DURATION=2m deploy/scripts/load-test.sh dev experiment
#
# The API address is the publicUrl of the environment's values file, so the requests take the
# same path as the browser (the port mapping of the Kind cluster and the NodePort). BASE_URL
# overrides it. staging has no demo user, so it needs EMAIL and PASSWORD of a real one.
#
# The summary is written to load-results/<environment>-<profile>[-<RESULTS_SUFFIX>].json and .md
# (git-ignored), or under RESULTS_DIR. The exit code is k6's: 99 means a threshold, that is an SLO, was missed.
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"

require_tools k6

environment="${1:-}"
profile="${2:-baseline}"
select_environment "${environment}"

# The first publicUrl in the api: block of the values file.
default_url="$(awk '/^api:/ { in_api = 1; next } /^[^ #]/ { in_api = 0 } in_api && $1 == "publicUrl:" { print $2; exit }' "${VALUES_FILE}")"
base_url="${BASE_URL:-${default_url}}"
if [ -z "${base_url}" ]; then
  echo "No api.publicUrl in ${VALUES_FILE}; set BASE_URL." >&2
  exit 1
fi

results_dir="${RESULTS_DIR:-${REPO_ROOT}/load-results}"
mkdir -p "${results_dir}"

# RESULTS_SUFFIX keeps two runs of the same profile apart (CI: the baseline before and after a
# failure injection).
results_name="${environment}-${profile}${RESULTS_SUFFIX:+-${RESULTS_SUFFIX}}"
k6_env=(-e "BASE_URL=${base_url}" -e "PROFILE=${profile}" -e "RESULTS=${results_dir}/${results_name}")
for name in RATE DURATION EMAIL PASSWORD; do
  if [ -n "${!name:-}" ]; then
    k6_env+=(-e "${name}=${!name}")
  fi
done

echo "== k6 ${profile} against ${base_url} (${NAMESPACE})"
k6 run --no-color "${k6_env[@]}" "${REPO_ROOT}/deploy/load/k6/api-load.js"
