#!/usr/bin/env bash
# Scans every file version in the whole Git history for secrets, with the pinned Trivy.
#
# Usage: bash .github/scripts/scan-history-secrets.sh [<repository directory>]
#
# Why: `trivy fs` only reads the files of the checked-out commit. A secret that was committed
# and deleted again is gone from the working tree, but it is still in every clone (README 5.4).
# This script writes each distinct file version (blob) that any commit of any ref ever
# contained into a scratch directory, under its original path, so Trivy applies the same path
# rules as in the working tree scan, and scans that directory.
#
# Exit codes, the same contract as the security gate:
#   0  the history was scanned completely and Trivy found no secret
#   1  Trivy found at least one secret (the blob, its path and the commit that added it are listed)
#   2  no trustworthy result: shallow clone, missing tool, Trivy failed, unreadable report.
#      A scan that did not run is never reported as a clean one.
#
# The report never repeats a found value: Trivy masks it, and only its rule, file and line are
# printed. The scratch directory holds copies of the history, so it is always removed.
set -euo pipefail

# Files larger than this are not text a secret rule can reasonably match (images, archives, lock
# files). They are counted and reported, not silently ignored.
MAX_BLOB_BYTES="${MAX_BLOB_BYTES:-1048576}"

repo="${1:-.}"
cd "${repo}"

for tool in git trivy jq; do
  command -v "${tool}" > /dev/null || { echo "${tool} is required." >&2; exit 2; }
done

if [ "$(git rev-parse --is-shallow-repository)" != "false" ]; then
  echo "This is a shallow clone, so most of the history is missing (use fetch-depth: 0)." >&2
  exit 2
fi

work="$(mktemp -d)"
trap 'rm -rf -- "${work}"' EXIT
blobs="${work}/blobs"
mkdir "${blobs}"

# Every object reachable from any ref, with its first path. A blob that appears under several
# paths is scanned once, under the first one.
scanned=0
skipped_large=0
skipped_path=0
while read -r sha type size path; do
  [ "${type}" = "blob" ] || continue
  if [ -z "${path}" ]; then
    skipped_path=$((skipped_path + 1))
    continue
  fi
  if [ "${size}" -gt "${MAX_BLOB_BYTES}" ]; then
    skipped_large=$((skipped_large + 1))
    continue
  fi
  # The paths come from Git objects of the pull request, so they are not trusted: a path that
  # leaves the scratch directory is not written.
  case "/${path}/" in
    */../* | */./*)
      skipped_path=$((skipped_path + 1))
      continue
      ;;
  esac
  target="${blobs}/${sha}/${path}"
  mkdir -p -- "$(dirname -- "${target}")"
  git cat-file blob "${sha}" > "${target}"
  scanned=$((scanned + 1))
done < <(git rev-list --objects --all | git cat-file --batch-check='%(objectname) %(objecttype) %(objectsize) %(rest)')

commits="$(git rev-list --all --count)"
echo "History: ${commits} commits, ${scanned} distinct file versions scanned, ${skipped_large} larger than ${MAX_BLOB_BYTES} bytes and ${skipped_path} without a usable path skipped."
if [ "${scanned}" -eq 0 ]; then
  echo "No file version was extracted, so nothing was scanned." >&2
  exit 2
fi

# The scan only collects (--exit-code 0), so that a finding (exit 1 below) and a failed scan
# (exit 2) stay different outcomes.
report="${work}/report.json"
if ! trivy fs --scanners secret --format json --exit-code 0 --output "${report}" "${blobs}" > "${work}/trivy.log" 2>&1; then
  cat "${work}/trivy.log" >&2
  echo "Trivy failed, so the history was not scanned." >&2
  exit 2
fi
if ! jq --exit-status '.SchemaVersion == 2' "${report}" > /dev/null 2>&1; then
  echo "The Trivy report is missing or has an unexpected schema, so the history was not scanned." >&2
  exit 2
fi

findings="$(jq --raw-output '[.Results[]?.Secrets[]?] | length' "${report}")"
if [ "${findings}" -eq 0 ]; then
  echo "No secret found in the history."
  exit 0
fi

echo "${findings} secret(s) found in the history:" >&2
jq --raw-output --arg blobs "${blobs}/" '
  .Results[]? | .Target as $target | .Secrets[]?
  | [$target, .RuleID, .Severity, (.StartLine | tostring)] | @tsv' "${report}" |
  while IFS=$'\t' read -r target rule severity line; do
    relative="${target#"${blobs}/"}"
    sha="${relative%%/*}"
    path="${relative#*/}"
    # The oldest commit that has this exact file version.
    commit="$(git log --all --format='%h' --find-object="${sha}" | tail -n 1)"
    echo "  ${rule} (${severity}) in ${path}, line ${line}, file version ${sha:0:12}, first in commit ${commit:-unknown}" >&2
  done
echo "First revoke or rotate the secret at the service that issued it. Removing it from the history does not make it safe again (README 5.4)." >&2
exit 1
