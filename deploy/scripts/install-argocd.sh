#!/usr/bin/env bash
# Installs Argo CD into the argocd namespace of the Kind cluster, or upgrades it to the
# pinned release. Running it again with the same pin changes nothing.
#
# Usage: deploy/scripts/install-argocd.sh
#
# The release is pinned three ways: its version, the commit its tag pointed to when it was
# reviewed (the download URL uses the commit, so a moved tag cannot change it) and the
# SHA-256 of the manifest. A manifest with another checksum is never applied. Upgrading Argo
# CD means changing these three values together, in a reviewed commit.
#
# The manifest is applied with the settings of deploy/argocd/install (kustomize, built into
# kubectl). Server-side apply, because the CustomResourceDefinitions are too large for the
# last-applied annotation of client-side apply.
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"

ARGOCD_VERSION=v3.6.6
ARGOCD_COMMIT=3d73af9026d331c8f939192cf76d7114dd39d8b7
ARGOCD_INSTALL_SHA256=5c6cc5d6f5ceb096106c593680ef0b99c49e70a0186bc8cd6f8c8ea868025d5e

require_tools kubectl curl sha256sum

work_dir="$(mktemp -d)"
trap 'rm -rf "${work_dir}"' EXIT

cp "${REPO_ROOT}"/deploy/argocd/install/*.yaml "${work_dir}/"
curl --fail --silent --show-error --location --output "${work_dir}/install.yaml" \
  "https://raw.githubusercontent.com/argoproj/argo-cd/${ARGOCD_COMMIT}/manifests/install.yaml"
(cd "${work_dir}" && echo "${ARGOCD_INSTALL_SHA256}  install.yaml" | sha256sum --check --strict)

echo "== Installing Argo CD ${ARGOCD_VERSION} (${KUBE_CONTEXT}/argocd)"
kubectl --context "${KUBE_CONTEXT}" apply --server-side --force-conflicts --field-manager=pocketadvisor-install -k "${work_dir}"

# Every component must be running before an Application is created, otherwise the first
# reconciliation only reports that the repo server cannot be reached.
for deployment in argocd-redis argocd-repo-server argocd-server argocd-applicationset-controller \
                  argocd-notifications-controller argocd-dex-server; do
  kubectl --context "${KUBE_CONTEXT}" -n argocd rollout status "deployment/${deployment}" --timeout 300s
done
kubectl --context "${KUBE_CONTEXT}" -n argocd rollout status statefulset/argocd-application-controller --timeout 300s

echo "Argo CD ${ARGOCD_VERSION} is running in ${KUBE_CONTEXT}/argocd."
