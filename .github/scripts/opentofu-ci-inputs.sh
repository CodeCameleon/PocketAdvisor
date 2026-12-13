#!/usr/bin/env bash
# Prepares the inputs of deploy/opentofu/platform for one CI run and hands them to the later
# steps of the job as environment variables (GITHUB_ENV):
#   TF_VAR_state_passphrase      a random passphrase for the encrypted state and plans of this run,
#   TF_VAR_database_credentials  throwaway credentials per environment (POSTGRES_USER, ci-<env>-throwaway),
#   TF_VAR_secure_store_files    a throwaway SecureStore per environment for those credentials, with
#                                random token secrets and a placeholder Resend key.
#
# The same throwaway values deploy/scripts/create-secrets.sh uses with GENERATE_SECURE_STORE=1.
# CI has no repository secrets: nothing here protects real data, and the state dies with the
# runner. The passphrase is still masked, so it never appears in the log.
#
# Usage: bash .github/scripts/opentofu-ci-inputs.sh   (needs the .NET SDK and POSTGRES_USER)
set -euo pipefail

: "${RUNNER_TEMP:?RUNNER_TEMP is not set}"
: "${GITHUB_ENV:?GITHUB_ENV is not set}"
: "${POSTGRES_USER:?POSTGRES_USER is not set}"

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"

passphrase="$(openssl rand -hex 32)"
echo "::add-mask::${passphrase}"

credentials=()
files=()
for environment in dev staging; do
  store_dir="${RUNNER_TEMP}/secure-store-${environment}"
  mkdir -p "${store_dir}"
  password="ci-${environment}-throwaway"
  POSTGRES_USER="${POSTGRES_USER}" POSTGRES_PASSWORD="${password}" \
    dotnet run "${repo_root}/.github/integration-tests/create-test-secure-store.cs" -- \
    "${store_dir}/secrets.bin" "${store_dir}/secrets.key"
  credentials+=("${environment} = { username = \"${POSTGRES_USER}\", password = \"${password}\" }")
  files+=("${environment} = { store = \"${store_dir}/secrets.bin\", key = \"${store_dir}/secrets.key\" }")
done

join_by_comma() {
  local IFS=,
  echo "$*"
}

{
  echo "TF_VAR_state_passphrase=${passphrase}"
  echo "TF_VAR_database_credentials={ $(join_by_comma "${credentials[@]}") }"
  echo "TF_VAR_secure_store_files={ $(join_by_comma "${files[@]}") }"
} >> "${GITHUB_ENV}"

echo "The inputs of deploy/opentofu/platform are set for dev and staging (stores in ${RUNNER_TEMP})."
