# Security policy

PocketAdvisor is a personal finance application developed for a university course. It is not a
production service, but it is built and checked as one: see section 5 of the [README](README.md)
for the pipeline, the image scan and security gate, the SBOMs and attestations, the secret scan and
the handling of secrets.

## Supported versions

Only the latest release published from `main` is supported. Older releases are not patched; use the
release that `dev` and `staging` run (`deploy/environments/*/values.yaml`).

## Reporting a vulnerability

Please do not open a public issue for a security problem. Report it privately through GitHub:
**Security** tab of the repository, **Report a vulnerability** (private vulnerability reporting).
If that is not available, contact the repository owner through the address on the GitHub profile
[CodeCameleon](https://github.com/CodeCameleon).

Describe what is affected (component, version or commit, endpoint or file), how to reproduce it and
what an attacker could do. Never include real credentials or personal data in a report; masked or
synthetic values are enough.

This is a one-person student project, so there is no guaranteed response time. A report is
acknowledged as soon as possible, and a confirmed problem is handled like a finding of the security
gate (README section 5.3): fixed in a new release, or accepted for a limited time with a documented,
expiring exception.

## If a secret has been exposed

Revoke or rotate it at the service that issued it first. Deleting it from the repository does not
make it safe again. The steps for every secret of this project are in README section 5.9.
