#!/usr/bin/env bash
# Creates (or updates) the namespace of an environment and the two Secrets the chart
# refers to, which never go into Git or into a values file:
#   - pocketadvisor-database: the username and password of the PostgreSQL superuser,
#   - pocketadvisor-secure-store: the SecureStore of the API (secrets.bin and secrets.key).
#
# Usage: deploy/scripts/create-secrets.sh <environment>
#
# Inputs (environment variables; POSTGRES_* are read from the repository's .env when unset):
#   POSTGRES_USER, POSTGRES_PASSWORD  The database credentials. They must match
#                                     ConnectionStrings:DefaultUsername and DefaultPassword
#                                     in the SecureStore.
#   SECURE_STORE, SECURE_KEY          The store and its key file. Default: the store of the
#                                     backend (Backend/PocketAdvisor.WebApplication/secrets.bin
#                                     and secrets.key), the same one docker-compose.yml mounts.
#   GENERATE_SECURE_STORE=1           Instead of an existing store, generates a throwaway one
#                                     for these credentials, with random token secrets and a
#                                     placeholder Resend key (needs the .NET SDK). Used by CI.
#
# The Secret manifests are piped to kubectl on stdin, so no secret value appears in a
# command line or in a temporary file. A changed Secret is not picked up by running pods:
# restart them afterwards (kubectl rollout restart).
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"

require_tools kubectl

select_environment "${1:-}"

if [ -z "${POSTGRES_USER:-}" ] || [ -z "${POSTGRES_PASSWORD:-}" ]; then
  if [ -f "${REPO_ROOT}/.env" ]; then
    # Only the two variables are taken from .env; nothing in it is executed.
    POSTGRES_USER="${POSTGRES_USER:-$(sed -n 's/^POSTGRES_USER=//p' "${REPO_ROOT}/.env" | tr -d '\r' | tail -n 1)}"
    POSTGRES_PASSWORD="${POSTGRES_PASSWORD:-$(sed -n 's/^POSTGRES_PASSWORD=//p' "${REPO_ROOT}/.env" | tr -d '\r' | tail -n 1)}"
  fi
fi
: "${POSTGRES_USER:?POSTGRES_USER is required (or set it in .env)}"
: "${POSTGRES_PASSWORD:?POSTGRES_PASSWORD is required (or set it in .env)}"

work_dir=""
if [ "${GENERATE_SECURE_STORE:-0}" = "1" ]; then
  work_dir="$(mktemp -d)"
  trap 'rm -rf "${work_dir}"' EXIT
  SECURE_STORE="${work_dir}/secrets.bin"
  SECURE_KEY="${work_dir}/secrets.key"
  POSTGRES_USER="${POSTGRES_USER}" POSTGRES_PASSWORD="${POSTGRES_PASSWORD}" \
    dotnet run "${REPO_ROOT}/.github/integration-tests/create-test-secure-store.cs" -- "${SECURE_STORE}" "${SECURE_KEY}"
fi
SECURE_STORE="${SECURE_STORE:-${REPO_ROOT}/Backend/PocketAdvisor.WebApplication/secrets.bin}"
SECURE_KEY="${SECURE_KEY:-${REPO_ROOT}/Backend/PocketAdvisor.WebApplication/secrets.key}"

for file in "${SECURE_STORE}" "${SECURE_KEY}"; do
  if [ ! -f "${file}" ]; then
    echo "${file} does not exist. See README section 2.2 or 2.3, or set GENERATE_SECURE_STORE=1." >&2
    exit 1
  fi
done

kubectl --context "${KUBE_CONTEXT}" create namespace "${NAMESPACE}" --dry-run=client -o yaml \
  | kubectl --context "${KUBE_CONTEXT}" apply -f -

kubectl --context "${KUBE_CONTEXT}" -n "${NAMESPACE}" apply -f - <<MANIFEST
apiVersion: v1
kind: Secret
metadata:
  name: pocketadvisor-database
  labels:
    app.kubernetes.io/part-of: pocketadvisor
type: Opaque
data:
  username: $(printf '%s' "${POSTGRES_USER}" | base64_one_line)
  password: $(printf '%s' "${POSTGRES_PASSWORD}" | base64_one_line)
---
apiVersion: v1
kind: Secret
metadata:
  name: pocketadvisor-secure-store
  labels:
    app.kubernetes.io/part-of: pocketadvisor
type: Opaque
data:
  secrets.bin: $(base64_one_line < "${SECURE_STORE}")
  secrets.key: $(base64_one_line < "${SECURE_KEY}")
MANIFEST

echo "The Secrets of ${NAMESPACE} are in place (context ${KUBE_CONTEXT})."
