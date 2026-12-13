#!/usr/bin/env bash
# Hands the environments of the Kind cluster over to Argo CD: installs Argo CD, then applies
# the root Application, which reconciles everything else from the main branch on GitHub
# (deploy/argocd/apps: the project and the Applications of dev and staging).
#
# Usage: deploy/scripts/bootstrap-gitops.sh
#
# Run create-secrets.sh for both environments first: the Secrets are the one input Argo CD
# does not get from Git. Afterwards, change the environments with pull requests to main, not
# with deploy.sh, which refuses to touch a namespace that Argo CD manages.
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"

require_tools kubectl

missing=()
for environment in dev staging; do
  for secret in pocketadvisor-database pocketadvisor-secure-store; do
    if ! kubectl --context "${KUBE_CONTEXT}" -n "pocketadvisor-${environment}" get secret "${secret}" > /dev/null 2>&1; then
      missing+=("pocketadvisor-${environment}/${secret}")
    fi
  done
done
if [ "${#missing[@]}" -gt 0 ]; then
  echo "Missing Secrets: ${missing[*]}. Run deploy/scripts/create-secrets.sh dev and staging first." >&2
  exit 1
fi

bash "${REPO_ROOT}/deploy/scripts/install-argocd.sh"

echo "== Applying the root Application (${KUBE_CONTEXT}/argocd)"
kubectl --context "${KUBE_CONTEXT}" apply -f "${REPO_ROOT}/deploy/argocd/bootstrap/project.yaml"
kubectl --context "${KUBE_CONTEXT}" apply -f "${REPO_ROOT}/deploy/argocd/bootstrap/root-app.yaml"

bash "${REPO_ROOT}/deploy/scripts/wait-for-app.sh" pocketadvisor-root "" 300
for environment in dev staging; do
  bash "${REPO_ROOT}/deploy/scripts/wait-for-app.sh" "pocketadvisor-${environment}" "" 900
done

cat <<MESSAGE

Argo CD manages dev and staging from main. The UI:
  kubectl --context ${KUBE_CONTEXT} -n argocd port-forward service/argocd-server 8443:443
  https://localhost:8443  (user admin; the self-signed certificate has to be accepted)
The initial admin password:
  kubectl --context ${KUBE_CONTEXT} -n argocd get secret argocd-initial-admin-secret -o jsonpath='{.data.password}' | base64 -d
MESSAGE
