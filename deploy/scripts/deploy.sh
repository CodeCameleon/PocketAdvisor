#!/usr/bin/env bash
# Installs or upgrades the PocketAdvisor release of an environment, then tests it.
#
# Usage: deploy/scripts/deploy.sh <environment> [extra helm arguments...]
#   deploy/scripts/deploy.sh dev                            (the published images the environment pins)
#   deploy/scripts/deploy.sh dev --values deploy/kind/local-images.values.yaml --set image.tag=0.4.0
#                                                           (locally built images, as CI does, not kept in Git)
#
# This is the manual way, for a cluster without Argo CD (and for CI). Where Argo CD manages
# an environment (README section 7), the script refuses to touch it: two tools writing the
# same objects would undo each other's changes. There the change goes through Git instead.
#
# Every step uses the same inputs (chart, environment values and the extra arguments), so the
# lint and the rendered manifest checked here are exactly what gets installed:
#   1. helm lint, which also validates the values against values.schema.json,
#   2. a server-side dry run of the rendered manifest against the cluster's API,
#   3. helm upgrade --install, waiting until every workload is ready,
#   4. helm test, which calls the API and the frontend through their Services.
# A failed release is not rolled back automatically: the old pods keep serving (maxUnavailable 0),
# and the decision to roll back (helm rollback) or fix forward is made by a person.
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"

require_tools kubectl helm

select_environment "${1:-}"
shift

for secret in pocketadvisor-database pocketadvisor-secure-store; do
  if ! kubectl --context "${KUBE_CONTEXT}" -n "${NAMESPACE}" get secret "${secret}" > /dev/null 2>&1; then
    echo "The Secret ${secret} is missing in ${NAMESPACE}. Run deploy/scripts/create-secrets.sh first." >&2
    exit 1
  fi
done

# An object that Argo CD applied carries its tracking annotation (the resource tracking
# method is "annotation", deploy/argocd/install/argocd-cm.yaml).
tracking_id="$(kubectl --context "${KUBE_CONTEXT}" -n "${NAMESPACE}" get deployment pocketadvisor-api \
  --output 'jsonpath={.metadata.annotations.argocd\.argoproj\.io/tracking-id}' --ignore-not-found 2> /dev/null || true)"
if [ -n "${tracking_id}" ]; then
  echo "${NAMESPACE} is managed by Argo CD (${tracking_id%%:*}). Change it with a pull request to main," \
    "see README section 7, or delete the Application first." >&2
  exit 1
fi

helm_inputs=("${CHART_DIR}" --namespace "${NAMESPACE}" --values "${VALUES_FILE}" "$@")

echo "== helm lint (${NAMESPACE})"
helm lint "${helm_inputs[@]}"

echo "== server-side dry run (${KUBE_CONTEXT}/${NAMESPACE})"
# The test pod is left out: it is only created by helm test, and a pod from an earlier
# failed test would make the dry run fail on an immutable field. Server-side apply, because
# client-side apply expects its own last-applied annotation on the objects Helm created.
# --force-conflicts, because the fields belong to Helm's field manager. Nothing is stored.
helm template "${RELEASE_NAME}" "${helm_inputs[@]}" --skip-tests \
  | kubectl --context "${KUBE_CONTEXT}" -n "${NAMESPACE}" apply --dry-run=server \
      --server-side --force-conflicts --field-manager=pocketadvisor-dry-run -f - > /dev/null

echo "== helm upgrade --install (${KUBE_CONTEXT}/${NAMESPACE})"
helm upgrade --install "${RELEASE_NAME}" "${helm_inputs[@]}" \
  --kube-context "${KUBE_CONTEXT}" \
  --history-max 10 \
  --wait --timeout 5m

echo "== helm test (${KUBE_CONTEXT}/${NAMESPACE})"
helm test "${RELEASE_NAME}" --kube-context "${KUBE_CONTEXT}" --namespace "${NAMESPACE}" --logs

helm history "${RELEASE_NAME}" --kube-context "${KUBE_CONTEXT}" --namespace "${NAMESPACE}" --max 5

# The APP VERSION column above is the chart's appVersion metadata, not what runs. The images:
kubectl --context "${KUBE_CONTEXT}" -n "${NAMESPACE}" get deployments \
  --output custom-columns='DEPLOYMENT:.metadata.name,IMAGE:.spec.template.spec.containers[0].image,READY:.status.readyReplicas'
