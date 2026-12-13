#!/usr/bin/env bash
# Restores the database of an environment from a dump of backup-database.sh.
#
# Usage: deploy/scripts/restore-database.sh <environment> <dump file> [--yes]
#
# The restore never overwrites the current database in place. It is built next to it, checked,
# and only then swapped in, so a failed restore changes nothing and a finished one can be undone:
#   1. The checksum of the dump must match its .sha256 file.
#   2. The dump is restored into a new database (<name>_restore) in one transaction
#      (--single-transaction --exit-on-error): it either arrives completely or not at all.
#   3. The restored database must contain the migration history of the API, otherwise it is not
#      a PocketAdvisor database, and it is dropped again.
#   4. The swap: new connections to the current database are refused, its sessions are ended,
#      it is renamed to <name>_before_restore_<time>, and the restored one gets its name.
#      The API opens new connections by itself and from then on works on the restored data.
#
# Nothing on the Kubernetes side is changed (no scaling, no restart), so the script works the
# same on an environment installed with deploy.sh and on one that Argo CD keeps in sync, where a
# scaled-down API would be scaled up again by the self-heal. The price is a short interruption:
# requests during the swap (well under a second) fail and are retried by the user.
#
# The previous database is kept, so undoing the restore is the same swap in the other direction.
# Once the restored data is confirmed, drop it with the command the script prints at the end.
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"

require_tools kubectl

environment="${1:-}"
dump="${2:-}"
confirmed="${3:-}"
select_environment "${environment}"
pod=pocketadvisor-db-0

kubectl_env() { kubectl --context "${KUBE_CONTEXT}" -n "${NAMESPACE}" "$@"; }

# psql in the database pod, as the database user, connected to the maintenance database
# "postgres", with the SQL on stdin. The database name and the suffix are psql variables, so they
# are quoted as identifiers by psql itself (:"name"), whatever their content.
psql_admin() {
  kubectl_env exec -i "${pod}" -c postgres -- env "SUFFIX=${suffix}" sh -c \
    'PGPASSWORD="$POSTGRES_PASSWORD" exec psql -h 127.0.0.1 -U "$POSTGRES_USER" -d postgres -X -q -t -A -v ON_ERROR_STOP=1 -v db="$POSTGRES_DB" -v suffix="$SUFFIX"'
}

if [ -z "${dump}" ] || [ ! -f "${dump}" ]; then
  echo "Usage: $0 <environment> <dump file> [--yes]. '${dump}' is not a file." >&2
  exit 2
fi
if [ ! -f "${dump}.sha256" ]; then
  echo "${dump}.sha256 is missing: without it the dump cannot be checked." >&2
  exit 1
fi

echo "== Checksum of ${dump}"
(cd "$(dirname "${dump}")" && sha256_check "$(basename "${dump}").sha256")

if [ "${confirmed}" != "--yes" ]; then
  echo "This replaces the data of ${NAMESPACE} (${KUBE_CONTEXT}) with ${dump}."
  read -r -p "Type the environment name to continue: " answer
  [ "${answer}" = "${environment}" ] || { echo "Cancelled." >&2; exit 1; }
fi

suffix="$(date -u +%Y%m%dT%H%M%SZ)"

echo "== Restoring into a new database next to the current one"
psql_admin << 'SQL'
SELECT format('DROP DATABASE IF EXISTS %I', :'db' || '_restore') \gexec
SELECT format('CREATE DATABASE %I TEMPLATE template0', :'db' || '_restore') \gexec
SQL

# The dump goes in through stdin. One transaction: an error leaves the new database empty.
if ! kubectl_env exec -i "${pod}" -c postgres -- sh -c \
  'PGPASSWORD="$POSTGRES_PASSWORD" exec pg_restore -h 127.0.0.1 -U "$POSTGRES_USER" -d "${POSTGRES_DB}_restore" --no-owner --no-privileges --single-transaction --exit-on-error' \
  < "${dump}"; then
  echo "pg_restore failed. The current database was not touched." >&2
  psql_admin <<< "SELECT format('DROP DATABASE IF EXISTS %I', :'db' || '_restore') \gexec" || true
  exit 1
fi

echo "== Checking the restored database"
migrations="$(kubectl_env exec "${pod}" -c postgres -- sh -c \
  'PGPASSWORD="$POSTGRES_PASSWORD" exec psql -h 127.0.0.1 -U "$POSTGRES_USER" -d "${POSTGRES_DB}_restore" -X -t -A -c "SELECT count(*) FROM \"__EFMigrationsHistory\""' \
  2> /dev/null || echo 0)"
if [ "${migrations:-0}" -lt 1 ]; then
  echo "The restored database has no migration history, so it is not a PocketAdvisor database." \
    "The current database was not touched." >&2
  psql_admin <<< "SELECT format('DROP DATABASE IF EXISTS %I', :'db' || '_restore') \gexec" || true
  exit 1
fi
echo "The restored database has ${migrations} applied migrations."

echo "== Swapping the restored database in"
# If the current database does not exist (it was lost), there is nothing to set aside.
# Refusing new connections first, then ending the sessions, leaves no time for the API to
# reconnect before the rename.
psql_admin << 'SQL'
SELECT EXISTS (SELECT FROM pg_database WHERE datname = :'db') AS current_exists \gset
\if :current_exists
  SELECT format('ALTER DATABASE %I WITH ALLOW_CONNECTIONS false', :'db') \gexec
  SELECT count(pg_terminate_backend(pid)) AS ended FROM pg_stat_activity WHERE datname = :'db' AND pid <> pg_backend_pid() \gset
  \echo 'Sessions of the current database ended:' :ended
  SELECT format('ALTER DATABASE %I RENAME TO %I', :'db', :'db' || '_before_restore_' || :'suffix') \gexec
\endif
SELECT format('ALTER DATABASE %I RENAME TO %I', :'db' || '_restore', :'db') \gexec
SQL

echo "Restored ${NAMESPACE} from ${dump}."
echo "The previous database is kept as <name>_before_restore_${suffix}. After checking the application, drop it with:"
echo "  kubectl --context ${KUBE_CONTEXT} -n ${NAMESPACE} exec ${pod} -c postgres -- sh -c \\"
echo "    'PGPASSWORD=\"\$POSTGRES_PASSWORD\" psql -h 127.0.0.1 -U \"\$POSTGRES_USER\" -d postgres -c \"DROP DATABASE \\\"\${POSTGRES_DB}_before_restore_${suffix}\\\"\"'"
