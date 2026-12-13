#!/usr/bin/env bash
# Waits until an Argo CD Application has finished a sync of the expected Git revision and
# everything it manages is healthy, then prints the result. Fails when the sync fails, or
# when that does not happen within the timeout.
#
# Usage: deploy/scripts/wait-for-app.sh <application> [revision] [timeout in seconds]
#   deploy/scripts/wait-for-app.sh pocketadvisor-dev
#   deploy/scripts/wait-for-app.sh pocketadvisor-dev "$(git rev-parse origin/main)" 600
#
# Three separate conditions, because each answers another question (README section 7.3):
#   - sync status Synced: the live objects match what Git describes,
#   - the last sync operation Succeeded, for the expected revision: it was applied, and the
#     PostSync smoke test (the chart's test pod) passed,
#   - health status Healthy: every Deployment and the StatefulSet finished their rollout.
# Without a revision, any revision counts. The check reads the Application object, so it
# needs kubectl only, not the argocd CLI.
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"

require_tools kubectl

application="${1:?Usage: wait-for-app.sh <application> [revision] [timeout in seconds]}"
expected_revision="${2:-}"
timeout="${3:-600}"

fields='{.status.sync.status}|{.status.health.status}|{.status.operationState.phase}|{.status.operationState.syncResult.revision}|{.status.sync.revision}|{.status.operationState.message}'
deadline=$(( $(date +%s) + timeout ))
last=""

while :; do
  state="$(kubectl --context "${KUBE_CONTEXT}" -n argocd get application "${application}" --output "jsonpath=${fields}" 2> /dev/null || true)"
  IFS='|' read -r sync health phase operation_revision sync_revision message <<< "${state}"

  if [ "${state}" != "${last}" ]; then
    echo "$(date +%H:%M:%S) ${application}: sync=${sync:-?} health=${health:-?} operation=${phase:-none} revision=${operation_revision:-?} ${message}"
    last="${state}"
  fi

  revision_matches=true
  if [ -n "${expected_revision}" ] && [ "${operation_revision}" != "${expected_revision}" ]; then
    revision_matches=false
  fi

  if ${revision_matches}; then
    case "${phase}" in
      Failed | Error)
        echo "The sync of ${application} at ${operation_revision} ended with ${phase}: ${message}" >&2
        exit 1
        ;;
    esac
    if [ "${sync}" = "Synced" ] && [ "${health}" = "Healthy" ] && [ "${phase}" = "Succeeded" ] \
      && { [ -z "${expected_revision}" ] || [ "${sync_revision}" = "${expected_revision}" ]; }; then
      echo "${application} is Synced and Healthy at ${sync_revision}; the last sync and its smoke test succeeded."
      exit 0
    fi
  fi

  if [ "$(date +%s)" -ge "${deadline}" ]; then
    echo "${application} did not become Synced and Healthy${expected_revision:+ at ${expected_revision}} within ${timeout} s." >&2
    exit 1
  fi
  sleep 5
done
