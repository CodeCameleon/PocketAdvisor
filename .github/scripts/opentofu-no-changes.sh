#!/usr/bin/env bash
# Plans OpenTofu stacks again and fails unless nothing is left to change.
#
# Run right after an apply, a plan without changes shows that the apply was complete and that
# the configuration is idempotent: the objects it created read back as exactly what it describes.
# The exit code of plan -detailed-exitcode has its own meaning, so it is read explicitly:
#   0  success, no changes,
#   2  success, but changes are planned (drift, or a configuration that never converges),
#   1  the plan itself failed.
#
# Usage: bash .github/scripts/opentofu-no-changes.sh <stack directory>...
set -euo pipefail

log="$(mktemp)"
trap 'rm -f "${log}"' EXIT

for stack in "$@"; do
  plan_rc=0
  tofu -chdir="${stack}" plan -input=false -no-color -detailed-exitcode > "${log}" 2>&1 || plan_rc=$?
  case "${plan_rc}" in
    0)
      echo "No changes: ${stack} is in the state it describes."
      ;;
    2)
      cat "${log}"
      echo "${stack} plans changes right after an apply." >&2
      exit 1
      ;;
    *)
      cat "${log}"
      echo "The plan of ${stack} failed (exit code ${plan_rc})." >&2
      exit 1
      ;;
  esac
done
