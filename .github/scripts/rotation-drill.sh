#!/usr/bin/env bash
# Rotation drill for the token secrets of the dev environment of a Kind cluster (README 5.9).
#
# It proves both sides of a rotation on the same operation (an authenticated API call):
#   - before the rotation, the JSON Web Token of a login is accepted (200), so the check works,
#   - after the rotation, the same token is rejected (401), because the signing secret changed,
#   - and a new login works, and its token is accepted (200).
# A new token alone would also be accepted by a rotation that changed nothing, and a rejected old
# token alone would also happen when the API is simply down, so both results are needed.
#
# The rotation is the same procedure as the documented one: replace the Secret that holds the
# SecureStore (deploy/scripts/create-secrets.sh, here with a freshly generated throwaway store with
# new random token secrets and the same database credentials), then restart the API, because a
# running pod does not read a changed Secret.
#
# Usage (needs the dev environment of README section 6, with its demo user, the .NET SDK, kubectl):
#   POSTGRES_USER=... POSTGRES_PASSWORD=... bash .github/scripts/rotation-drill.sh
#
# The tokens are never printed and never put on a command line: curl reads the header from a file
# descriptor.
set -euo pipefail

: "${POSTGRES_USER:?POSTGRES_USER is required (the database user of the dev environment)}"
: "${POSTGRES_PASSWORD:?POSTGRES_PASSWORD is required (the database password of the dev environment)}"

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
context="${KUBE_CONTEXT:-kind-pocketadvisor}"
namespace=pocketadvisor-dev
api="${API_URL:-http://localhost:5300}"

kubectl_dev() { kubectl --context "${context}" -n "${namespace}" "$@"; }

login() {
  curl --silent --show-error --fail --max-time 10 \
    --header 'Content-Type: application/json' \
    --data '{"email":"admin@pocketadvisor.dev","password":"Admin12!"}' \
    "${api}/api/sessions/login" | jq --raw-output '.jsonWebToken // .JsonWebToken // empty'
}

# The status code of an authenticated request. The token travels through a file descriptor.
status_with() {
  curl --silent --output /dev/null --write-out '%{http_code}' --max-time 10 \
    --config <(printf 'header = "Authorization: Bearer %s"\n' "$1") "${api}/api/accounts" || true
}

wait_for_status() {
  local token="$1" expected="$2" description="$3" status
  for _ in $(seq 1 30); do
    status="$(status_with "${token}")"
    if [ "${status}" = "${expected}" ]; then
      echo "OK: ${description} (HTTP ${status})."
      return 0
    fi
    sleep 2
  done
  echo "FAILED: ${description}: HTTP ${status}, expected ${expected}." >&2
  return 1
}

store_fingerprint() {
  kubectl_dev get secret pocketadvisor-secure-store --output jsonpath='{.data.secrets\.bin}' | sha256sum | cut --delimiter=' ' --fields=1
}

old_token="$(login)"
[ -n "${old_token}" ] || { echo "The login before the rotation returned no token." >&2; exit 1; }
wait_for_status "${old_token}" 200 "before the rotation, the token of a login is accepted"
before="$(store_fingerprint)"

echo "Rotating the token secrets of ${namespace}."
GENERATE_SECURE_STORE=1 bash "${repo_root}/deploy/scripts/create-secrets.sh" dev
after="$(store_fingerprint)"
if [ "${before}" = "${after}" ]; then
  echo "FAILED: the Secret with the SecureStore did not change." >&2
  exit 1
fi

kubectl_dev rollout restart deployment/pocketadvisor-api
kubectl_dev rollout status deployment/pocketadvisor-api --timeout 180s

# The old pod may still answer for a moment after the rollout, so the old token is tried until it
# is rejected. If it is never rejected, the rotation did not take effect and this fails.
wait_for_status "${old_token}" 401 "after the rotation, the old token is rejected"

new_token="$(login)"
[ -n "${new_token}" ] || { echo "The login after the rotation returned no token." >&2; exit 1; }
if [ "${new_token}" = "${old_token}" ]; then
  echo "FAILED: the login after the rotation returned the old token." >&2
  exit 1
fi
wait_for_status "${new_token}" 200 "after the rotation, a new login works and its token is accepted"
echo "The token secrets of ${namespace} were rotated: the old token is rejected, a new one is accepted."
