#!/usr/bin/env bash
# Checks the history scan with a throwaway repository, so a scan that cannot find anything
# does not pass unnoticed (README 5.4):
#
#   1. A history without a secret passes (positive control).
#   2. A private key is committed and deleted again in the next commit. The files of the final
#      commit are clean, so the working tree scan passes, but the history scan must fail (negative
#      control). This is the case the working tree scan cannot see.
#
# The key is generated here with OpenSSL and never leaves the temporary directory, which is
# removed at the end. Nothing in this repository contains a key or a secret-shaped value.
#
# Usage: bash .github/scripts/test-history-scan.sh
# Needs git, openssl and trivy on the PATH.
set -euo pipefail

scan="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/scan-history-secrets.sh"

work="$(mktemp -d)"
trap 'rm -rf -- "${work}"' EXIT
repo="${work}/repo"

# The throwaway repository must not depend on, or change, the configuration of the machine.
export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_SYSTEM=/dev/null
git init --quiet "${repo}"
git -C "${repo}" config user.name "history-scan-test"
git -C "${repo}" config user.email "history-scan-test@example.invalid"
git -C "${repo}" config commit.gpgsign false

printf 'a file without any secret\n' > "${repo}/notes.txt"
git -C "${repo}" add notes.txt
git -C "${repo}" commit --quiet --message "A clean file."

expect_exit() {
  local expected="$1" description="$2" actual
  set +e
  bash "${scan}" "${repo}" > "${work}/output.log" 2>&1
  actual=$?
  set -e
  if [ "${actual}" -ne "${expected}" ]; then
    cat "${work}/output.log" >&2
    echo "FAILED: ${description}: the history scan exited with ${actual}, expected ${expected}." >&2
    exit 1
  fi
  echo "OK: ${description} (exit ${actual})."
}

expect_exit 0 "a history without a secret passes"

openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 -out "${repo}/leaked.pem" 2> /dev/null
git -C "${repo}" add leaked.pem
git -C "${repo}" commit --quiet --message "Added a key by mistake."
git -C "${repo}" rm --quiet leaked.pem
git -C "${repo}" commit --quiet --message "Removed the key again."

if [ -e "${repo}/leaked.pem" ]; then
  echo "FAILED: the key is still in the working tree." >&2
  exit 1
fi

# The same Trivy rules on the files of the last commit: nothing to find, which is the gap.
trivy fs --scanners secret --exit-code 1 --format table "${repo}" > /dev/null
echo "OK: the working tree scan of the last commit passes, the key is only in the history."

expect_exit 1 "the deleted key is found in the history"
if ! grep --quiet 'leaked.pem' "${work}/output.log" || grep --quiet 'BEGIN' "${work}/output.log"; then
  cat "${work}/output.log" >&2
  echo "FAILED: the report must name the file and must not repeat the key." >&2
  exit 1
fi
echo "OK: the report names the file and does not repeat the key."

# A shallow clone is an error, never a clean result.
git clone --quiet --depth 1 "file://${repo}" "${work}/shallow"
set +e
bash "${scan}" "${work}/shallow" > "${work}/shallow.log" 2>&1
actual=$?
set -e
if [ "${actual}" -ne 2 ]; then
  cat "${work}/shallow.log" >&2
  echo "FAILED: a shallow clone must end in exit 2, it exited with ${actual}." >&2
  exit 1
fi
echo "OK: a shallow clone is an error (exit 2), not a clean result."
