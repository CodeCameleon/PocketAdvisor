#!/usr/bin/env bash
# Backup and restore drill for the dev environment of a Kind cluster (README section 10.2).
#
# It proves that the backup is usable, by losing what the backup is for: the database volume.
#   1. Account A is created through the API, the row counts of every table are recorded, and
#      backup-database.sh takes a backup.
#   2. Account B is created after the backup. It stands for everything written between the last
#      backup and the loss, which a restore cannot bring back (the recovery point).
#   3. The StatefulSet and the PersistentVolumeClaim of the database are deleted, so the volume
#      and its data are gone (Kind's provisioner deletes the volume with the claim).
#   4. deploy.sh installs the environment again: a new, empty volume and an empty database. The
#      check that the migration history is gone proves the data really was lost.
#   5. restore-database.sh restores the backup.
#   6. The row counts must equal those of step 1, account A must be back and account B must not.
# The time from the loss to the verified restore is reported as the measured recovery time.
#
# Usage (needs the dev environment of README section 6 with its demo user, kubectl, helm, jq):
#   APP_VERSION=<the tag the environment runs> bash .github/scripts/backup-restore-drill.sh
# APP_VERSION is needed to reinstall the same version with deploy.sh, as in the CI job.
set -euo pipefail

: "${APP_VERSION:?APP_VERSION is required (the image tag dev runs, to reinstall the same version)}"

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
context="${KUBE_CONTEXT:-kind-pocketadvisor}"
namespace=pocketadvisor-dev
api="${API_URL:-http://localhost:5300}"
backup_dir="${BACKUP_DIR:-${RUNNER_TEMP:-/tmp}/pocketadvisor-backups}"
run_id="${GITHUB_RUN_ID:-local}-$(date -u +%H%M%S)"

kubectl_dev() { kubectl --context "${context}" -n "${namespace}" "$@"; }

# psql as the database user, in the database of the environment.
sql() {
  kubectl_dev exec pocketadvisor-db-0 -c postgres -- sh -c \
    'PGPASSWORD="$POSTGRES_PASSWORD" exec psql -h 127.0.0.1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" -X -t -A -c "$1"' sh "$1"
}

# The exact row count of every table, one "table=count" line each, sorted.
row_counts() {
  sql "SELECT table_name || '=' || (xpath('/row/c/text()', query_to_xml(format('SELECT count(*) AS c FROM %I.%I', table_schema, table_name), false, true, '')))[1]::text FROM information_schema.tables WHERE table_schema = 'public' AND table_type = 'BASE TABLE' ORDER BY table_name"
}

login() {
  curl --silent --show-error --fail --max-time 10 \
    --header 'Content-Type: application/json' \
    --data '{"email":"admin@pocketadvisor.dev","password":"Admin12!"}' \
    "${api}/api/sessions/login" | jq --raw-output '.jsonWebToken // empty'
}

# An authenticated request. The token travels through a file descriptor, never on a command line.
authed() {
  local token="$1"
  shift
  curl --silent --show-error --fail --max-time 10 \
    --config <(printf 'header = "Authorization: Bearer %s"\n' "${token}") "$@"
}

create_account() {
  authed "$1" --output /dev/null --header 'Content-Type: application/json' \
    --data "{\"name\":\"$2\",\"balance\":0,\"currencyCode\":978}" "${api}/api/accounts"
}

account_names() {
  authed "$1" "${api}/api/accounts" | jq --raw-output '.[].name'
}

wait_healthy() {
  for _ in $(seq 1 60); do
    [ "$(curl --silent --max-time 5 "${api}/health" || true)" = "Healthy" ] && return 0
    sleep 2
  done
  echo "dev did not report Healthy." >&2
  return 1
}

account_a="drill-a-${run_id}"
account_b="drill-b-${run_id}"

echo "== 1. Account A, row counts, backup"
token="$(login)"
[ -n "${token}" ] || { echo "The login returned no token." >&2; exit 1; }
create_account "${token}" "${account_a}"
counts_at_backup="$(row_counts)"
backup_log="$(bash "${repo_root}/deploy/scripts/backup-database.sh" dev "${backup_dir}")"
echo "${backup_log}"
dump="$(ls -t "${backup_dir}"/dev-*.dump | head -n 1)"
backup_time="$(date +%s)"

echo "== 2. Account B, after the backup"
create_account "${token}" "${account_b}"

echo "== 3. Losing the database volume"
loss_time="$(date +%s)"
kubectl_dev delete statefulset pocketadvisor-db --wait=true
kubectl_dev wait --for=delete pod/pocketadvisor-db-0 --timeout=120s || true
kubectl_dev delete pvc data-pocketadvisor-db-0 --wait=true --timeout=120s
if kubectl_dev get pvc data-pocketadvisor-db-0 > /dev/null 2>&1; then
  echo "The volume claim still exists." >&2
  exit 1
fi

echo "== 4. Reinstalling dev: a new, empty volume"
bash "${repo_root}/deploy/scripts/deploy.sh" dev \
  --values "${repo_root}/deploy/kind/local-images.values.yaml" --set-string "image.tag=${APP_VERSION}"
# Unless the API restarted in between (and migrated the new database), the schema is gone.
# Either way the accounts written before must be gone, which is checked without the API. Two
# queries, because PostgreSQL resolves every table of a statement before it runs it, so a query
# that only reads "Accounts" when it exists still fails when it does not.
if [ "$(sql "SELECT to_regclass('public.\"Accounts\"') IS NOT NULL")" = "t" ]; then
  lost="$(sql "SELECT count(*) FROM \"Accounts\" WHERE \"Name\" IN ('${account_a}', '${account_b}')")"
  [ "${lost}" = "0" ] || { echo "The new database still has the drill accounts: the data was not lost." >&2; exit 1; }
  echo "The new database was migrated again, but it does not have the drill accounts: the data is lost."
else
  echo "The new database has no Accounts table: the data is lost."
fi

echo "== 5. Restoring the backup"
bash "${repo_root}/deploy/scripts/restore-database.sh" dev "${dump}" --yes

echo "== 6. Checking the restored data"
counts_restored="$(row_counts)"
if [ "${counts_restored}" != "${counts_at_backup}" ]; then
  echo "The row counts differ from those at the backup:" >&2
  diff <(echo "${counts_at_backup}") <(echo "${counts_restored}") >&2 || true
  exit 1
fi
echo "All $(echo "${counts_restored}" | wc -l | tr -d ' ') tables have the row counts of the backup."
wait_healthy
# The swap ended the API's open connections. Npgsql drops a broken connection from its pool on
# first use, so the first request after the swap may still fail once. At most 4 tries: the login
# allows 5 requests per minute, and the failed ones count too.
token=""
for _ in 1 2 3 4; do
  token="$(login || true)"
  [ -n "${token}" ] && break
  sleep 3
done
[ -n "${token}" ] || { echo "The login after the restore returned no token." >&2; exit 1; }
names="$(account_names "${token}")"
grep --quiet --fixed-strings --line-regexp "${account_a}" <<< "${names}" \
  || { echo "Account A, created before the backup, is missing." >&2; exit 1; }
if grep --quiet --fixed-strings --line-regexp "${account_b}" <<< "${names}"; then
  echo "Account B, created after the backup, is present: the restore did not use the backup." >&2
  exit 1
fi
echo "Account A is back; account B, written after the backup, is lost as expected."

recovered_time="$(date +%s)"
recovery_seconds=$((recovered_time - loss_time))
report="### Backup and restore drill (dev)

| Measure | Value |
|---|---|
| Backup | \`$(basename "${dump}")\`, $(wc -c < "${dump}" | tr -d ' ') bytes |
| Tables compared after the restore | $(echo "${counts_restored}" | wc -l | tr -d ' '), all equal |
| Written before the backup (account A) | restored |
| Written after the backup (account B) | lost: the recovery point is the last backup |
| Time from the loss of the volume to verified data | ${recovery_seconds} s (reinstall, restore, checks) |
| Time between the backup and the loss | $((loss_time - backup_time)) s |
"
echo "${report}"
if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then
  echo "${report}" >> "${GITHUB_STEP_SUMMARY}"
fi
