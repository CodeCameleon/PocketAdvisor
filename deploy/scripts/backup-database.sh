#!/usr/bin/env bash
# Takes a logical backup of the database of an environment, outside the cluster.
#
# Usage: deploy/scripts/backup-database.sh <environment> [output directory]
#   deploy/scripts/backup-database.sh dev                 (into backups/, git-ignored)
#   deploy/scripts/backup-database.sh dev /mnt/nas/pa     (somewhere off the machine)
#
# The persistent volume of the database survives a pod, a rollback and a reinstall (README 6.7),
# but it is not a backup: it is lost with the cluster, the node or a deleted claim, and a wrong
# change in the data is on it at once. This script writes a copy that is independent of all of
# that:
#   1. pg_dump in the database pod, custom format, streamed to this machine. pg_dump reads one
#      consistent snapshot, so the API can keep running and the copy is still consistent.
#   2. pg_restore --list in the same pod reads the table of contents of the written file, so a
#      truncated or corrupt file fails here, not on the day it is needed.
#   3. A SHA-256 file next to the dump. restore-database.sh refuses a dump that does not match it.
# The file is only given its final name after all three steps, so a failed run never leaves
# something that looks like a backup.
#
# What the copy does not contain: the Secrets (the database password and the SecureStore of the
# API), which are inputs of OpenTofu (README 9) and kept by whoever keeps those inputs.
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"

require_tools kubectl

environment="${1:-}"
select_environment "${environment}"
output_dir="${2:-${REPO_ROOT}/backups}"
pod=pocketadvisor-db-0

kubectl_env() { kubectl --context "${KUBE_CONTEXT}" -n "${NAMESPACE}" "$@"; }

if ! kubectl_env get pod "${pod}" > /dev/null 2>&1; then
  echo "There is no database pod ${pod} in ${NAMESPACE} (${KUBE_CONTEXT})." >&2
  exit 1
fi

mkdir -p "${output_dir}"
name="${environment}-$(date -u +%Y%m%dT%H%M%SZ).dump"
file="${output_dir}/${name}"
partial="${file}.partial"
trap 'rm -f "${partial}"' EXIT

echo "== pg_dump (${KUBE_CONTEXT}/${NAMESPACE}) -> ${file}"
# The credentials come from the environment variables of the container (the Secret of the
# environment), so they never appear on this machine or on a command line.
kubectl_env exec "${pod}" -c postgres -- sh -c \
  'PGPASSWORD="$POSTGRES_PASSWORD" exec pg_dump -h 127.0.0.1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" --format=custom --no-owner --no-privileges' \
  > "${partial}"

echo "== pg_restore --list (reads the written file back)"
entries="$(kubectl_env exec -i "${pod}" -c postgres -- pg_restore --list < "${partial}" | grep -c ' TABLE DATA ' || true)"
if [ "${entries}" -lt 1 ]; then
  echo "The dump has no table data. Nothing was kept." >&2
  exit 1
fi

mv "${partial}" "${file}"
trap - EXIT
(cd "${output_dir}" && sha256_file "${name}" > "${name}.sha256")

echo "Backup of ${NAMESPACE}: ${file} ($(wc -c < "${file}" | tr -d ' ') bytes, ${entries} tables with data)."
echo "Checksum: ${file}.sha256"
