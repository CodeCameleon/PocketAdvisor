#!/usr/bin/env bash
# Plans and applies one OpenTofu stack in CI, the same steps as README section 9.3:
#   1. init with the committed lock file only (-lockfile=readonly), so a provider that is not
#      exactly the reviewed release fails here instead of being installed,
#   2. plan, saved to a file (encrypted, like the state),
#   3. the planned action of every address, read from that saved plan (only addresses and
#      actions: the plan contains secret values),
#   4. apply of exactly that saved plan, not of a new one.
#
# Usage: bash .github/scripts/opentofu-apply.sh <stack directory>
# Needs TF_VAR_state_passphrase (and the inputs of the stack) in the environment.
set -euo pipefail

stack="${1:?Usage: opentofu-apply.sh <stack directory>}"

tofu -chdir="${stack}" init -input=false -lockfile=readonly
tofu -chdir="${stack}" plan -input=false -compact-warnings -out=tfplan

echo "== Planned actions (${stack})"
tofu -chdir="${stack}" show -json tfplan \
  | jq -r '.resource_changes[]? | "\(.change.actions | join(",")) \(.address)"'

tofu -chdir="${stack}" apply -input=false -compact-warnings tfplan
