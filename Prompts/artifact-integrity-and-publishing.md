# CI Artifact Integrity, Image Publishing and Digest Pinning

**Date:** 2026-12-12

---

## Turn 1

### User Prompt

> I want you to check whether the 4. criteria is satisfied. I think the was some issue with the current way the CI stores and retrives the artifact based on the hash

### Assistant Thinking

Criterion 4 is "Artifact management, security scanning, SBOM, and secret management" (7 points). Searched the project's DevSecOps notes (5. gyakorlat) for SBOM, digest, secret and provenance guidance. Read `.github/workflows/ci.yml`, `install-trivy.sh`, `image-config-digest.sh`, `security-policy.json`, `dependabot.yml`, the `security_gate.py` header, both Dockerfiles, `.gitignore`, the README (sections 2.2, 5.2-5.4) and `DOCUMENTATION.md`. Findings:
- The scanning, SBOM and gate parts are solid.
- `SHA256SUMS` and `build-info.json` (with the recorded image ID) travel inside the same artifact as the tars, so the verification is circular.
- Artifact names are fixed per commit and no `overwrite` is set, so a re-run would conflict at upload.
- No signing, attestation or provenance, and no registry (artifacts live 7/14 days only).
- Base images are pinned by tag only.
- `secrets.bin` is committed (key ignored, never in history), with no documented rotation procedure.

No files were changed in this turn.

### Assistant Response

**Criterion 4 is mostly satisfied, roughly 5-6 of 7.** The hash checks work, but the artifact handling around them is weak.

**Solid:** pinned Trivy with checksum-verified install; CycloneDX SBOM and vulnerability report per image; `security_gate.py` with PASS/BLOCK/ERROR, expiring exceptions and its own tests; secret scan of the checked-out files; actions pinned by SHA; Dependabot; lockfiles enforced; reports kept even when the gate fails.

**Hash and artifact problems**
1. The check is circular: `SHA256SUMS` and `build-info.json` are in the same artifact as the archives. Fix: pass the image ID and archive SHA-256 as `build` job outputs and compare against `needs.build.outputs.*`.
2. Re-runs will probably fail: fixed artifact names (`candidate-images-${{ github.sha }}` etc.), no `overwrite`, and `upload-artifact` v4+ rejects duplicate names in a run (not confirmed without a re-run).
3. The SBOM is not signed or attested and there is no provenance. Probably the biggest loss of points.
4. Candidate images live 7 days and reports 14; there is no registry or release store.
5. Base images are pinned by tag only, so `--pull` can give a different image on a different day.

**Secret management:** `secrets.bin` is tracked (encrypted, key ignored). It is documented and defensible but the weakest point. `.env` and `secrets.key` were never committed. The throwaway CI DB password is fine. No rotation procedure is documented.

**Suggested order:** job outputs, re-run-safe names, attest provenance and SBOM and push the scanned image to GHCR by digest, pin base images by digest, add a rotation note.

No files changed or committed.

---

## Turn 2

### User Prompt

> Yes, but work on a new branch.

### Assistant Thinking

Created branch `fix/artifact-integrity` (a branch is not a commit, so the no-commit rule holds). Tried to look up the base-image digests; mcr.microsoft.com and Docker Hub are blocked by the allowlist in both the device shell and the cloud shell, so the Dockerfile pinning was deferred rather than inventing digests. Edited `ci.yml` with a Python script on the device: build job outputs, verification against outputs in `image-scan` and `integration-tests`, and `-${{ github.run_attempt }}` appended to every artifact name. A first regex missed the `security-reports-${{ matrix.image }}-...` name, fixed with `sed`. Updated README section 5.2 and the artifact names. YAML parses; `actionlint` is not installed.

### Assistant Response

Changes on `fix/artifact-integrity`, uncommitted:
- **Hash check:** the `build` job publishes each image's ID and archive SHA-256 as job outputs (`api_image_id`, `web_image_id`, `api_sha256`, `web_sha256`). `image-scan` and `integration-tests` compare the downloaded archives against `needs.build.outputs.*` instead of the `build-info.json` and `SHA256SUMS` from the artifact.
- **Re-runs:** all artifact names end in `-${{ github.run_attempt }}`.
- README 5.2 updated.

Base-image digests were not done because the registries are blocked here; the user can run `docker buildx imagetools inspect <image:tag>` and send the digests. Provenance/attestation and GHCR push remain open.

---

## Turn 3

### User Prompt

> Alright, can we move onto that?

### Assistant Thinking

Checked that GitHub is reachable and looked up the latest tags with `git ls-remote`: `actions/attest-build-provenance` v4.2.2 (`4d101475...`) and `actions/attest-sbom` v4.1.0 (`c6043329...`), both pinned by commit SHA. Designed a `publish` job (matrix over both images): only on a push to `main`, `needs: [build, image-scan, integration-tests]`, job-level permissions `contents: read`, `packages: write`, `id-token: write`, `attestations: write`. Registry names must be lower case, so the image ref uses `${GITHUB_REPOSITORY,,}`. Login uses `docker login --password-stdin` with the run token instead of an extra action. Added README section 5.7 and a `DOCUMENTATION.md` note, and reworded the "no job uses secrets" comments.

### Assistant Response

Added a `publish` job to `ci.yml` (YAML parses, pipeline not run):
- Runs only on a push to `main`, after build, image scan (security gate) and integration tests.
- Per image: repeats the archive checks against the `build` job outputs, checks that the SBOM and scan are about the same image ID, checks the loaded layers against the archive, pushes to `ghcr.io/<owner>/<repo>/<image>:<commit>` and reads back the pushed digest.
- Attaches a build provenance attestation and an SBOM attestation (`sbom.cdx.json`) to that digest, keyless via the run's OIDC identity.
- It is the only job with extra permissions.

README section 5.7 documents `gh attestation verify` commands. Things to check: GHCR and attestations on a private repo need a supporting plan, and the first `main` push should be verified with `gh attestation verify`. `publish` is intentionally not a required check.

---

## Turn 4

### User Prompt

> Where and how should I run this docker command?

### Assistant Response

Run it in any terminal on the user's own computer (PowerShell is fine) with Docker Desktop running; it only queries the registries and builds or downloads nothing:

```powershell
docker buildx imagetools inspect mcr.microsoft.com/dotnet/sdk:11.0
docker buildx imagetools inspect mcr.microsoft.com/dotnet/aspnet:11.0
docker buildx imagetools inspect node:26-alpine
docker buildx imagetools inspect nginx/nginx-unprivileged:1.31-alpine-slim
```

Copy the top-level `Digest: sha256:...` line (the multi-platform index digest), not the per-platform digests under `Manifests:`. `docker manifest inspect` is an alternative but prints JSON.

---

## Turn 5

### User Prompt

> ```
> mcr.microsoft.com/dotnet/sdk:11.0
> Digest:    sha256:6a14ece77c00a311b43289dd63ba7ae5aec70242374648fb9c32e629a1434f7d
> ```
>
> ```
> mcr.microsoft.com/dotnet/aspnet:11.0
> Digest:    sha256:ec42ae2b180bd5ac1bb71d9aa746edacde13428a75ebc4d859917742a63edc30
> ```
>
> ```
> node:26-alpine
> Digest:    sha256:86e5f875d14818ce8131f24a3e8936c20694140045b8f03b645e60534852424e
> ```
>
> ```
> nginx/nginx-unprivileged:1.31-alpine-slim
> Digest:    sha256:bbe2a77dfa00129a3a321f4589d1c2c21d5ffb4be1d7912cca6a596e9357c957
> ```
>
> Here they are.

### Assistant Thinking

Pinned the four `FROM` lines with a Python script that asserts each old string occurs exactly once. Checked `.hadolint.yaml`: the trusted registries are still `mcr.microsoft.com` and `docker.io`. Kept `--pull` (harmless with a digest). Added a README 5.2 note on pinning, the remaining `apt-get upgrade` / `apk upgrade` non-determinism, and how to update a digest.

### Assistant Response

All four base images are pinned by digest (`tag@sha256:...`) in `Backend/Dockerfile` and `Frontend/Dockerfile`, on `fix/artifact-integrity`, uncommitted. README 5.2 has a note on the pinning and on updating a digest. The runtime images still upgrade OS packages on top of the base, so builds of the same commit on different days can differ; the gate and image ID show what each run built. Not built here; the user should run `docker build Backend` and `docker build Frontend` locally before pushing. Changed and waiting for review and commit by the user: `ci.yml`, both Dockerfiles, `README.md`, `DOCUMENTATION.md`. No commits made (project rule).

---

## Turn 6

### User Prompt

> Export

### Assistant Response

Exported to `Prompts/artifact-integrity-and-publishing.md`.
