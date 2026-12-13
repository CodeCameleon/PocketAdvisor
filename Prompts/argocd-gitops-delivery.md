# Argo CD GitOps Delivery and Automated Release Management

**Date:** 2026-12-13

---

## Turn 1

### User Prompt

> Now I want you to do the CD criteria part with Argo CD

### Assistant Thinking

- Read the course notes (8. gyakorlat – Helm és GitOps): GitOps principles (declarative, versioned, pulled, continuously reconciled), Application/AppProject, Helm under Argo CD (Argo owns the lifecycle, no `helm history`), Sync vs Health, self-heal vs prune, promotion of the same artifact by digest, rollback by `git revert`, secrets never in Git.
- Explored the repo: Helm chart `deploy/charts/pocketadvisor`, environments `deploy/environments/{dev,staging}/values.yaml` (local images, `pullPolicy: Never`), scripts `deploy/scripts/*`, CI (`ci.yml`) with build-once archives, image scan, integration tests, Kind deployment, and `publish` to GHCR by digest with build provenance + SBOM attestations. Rulesets on `main` and `dev` require PRs and status checks.
- Checked Argo CD: current stable is v3.6.6 (tag commit `3d73af9026d331c8f939192cf76d7114dd39d8b7`, `install.yaml` SHA-256 `5c6cc5d6…25d5e`). Argo CD 3.x tracks resources by annotation (so `releaseName: pocketadvisor` is safe), ignores Helm `test` hooks (so the smoke test pod also gets `argocd.argoproj.io/hook: PostSync`), and appends Helm delete policies to Argo's (so `hook-succeeded` was removed to keep the pod's log).
- Design decisions: Argo tracks `main`; env values files pin GHCR images by commit tag + digests; local images via an override file for `deploy.sh`/CI; a release workflow opens PRs (dev after each published build of `main` that changed `Backend/`/`Frontend/`, staging by manual promotion copying dev's digests), verifies provenance with `gh attestation verify`, and dispatches CI on the release branch because PRs made with `GITHUB_TOKEN` start no workflows; loop avoided by skipping when the application directories did not change.
- Validated with actionlint, shellcheck, mikefarah yq (found yq drops blank lines → switched the release edit to `sed` + a yq check) and kubeconform with Argo CRD schemas. Helm could not be run (download host blocked); a kustomize test-build was blocked by a safety check. `.github/` files could not be written to the device, so they were delivered as attachments.

### Assistant Response

The Argo CD setup is done and the files are in your repo, but three of them need you to copy them in by hand. I couldn't write into `.github/`, so `ci.yml`, `release.yml` and `load-candidate-images.sh` are attached here. Nothing has run on a real cluster yet. The first real test will be the new `Argo CD sync` CI job. Nothing is committed, and you're still on `dev`, so `git switch -c feature/argocd-gitops` will carry the changes over.

**How it works:**
- **Install:** Argo CD v3.6.6, pinned to the release commit and checked against the manifest's SHA-256 before it's applied (`deploy/argocd/install/`, `install-argocd.sh`).
- **Desired state in Git:** a root Application keeps the project and the dev and staging Applications in sync from `main` (`deploy/argocd/bootstrap/` and `apps/`). Sync is automatic, and Argo CD also undoes manual changes on the cluster (self-heal) and deletes objects removed from the chart (prune).
- **Project limits:** the project only allows this repo, the two namespaces and the kinds the chart renders. Secrets are left off on purpose, so they still never come from Git.
- **Smoke test after every sync:** Argo CD ignores Helm test hooks, so the chart's smoke-test pod now also runs after each sync. If it fails, the sync fails. The chart version is now 0.2.0.
- **What an environment runs:** each environment's `values.yaml` now pins the published GHCR images by commit and digest. `deploy/kind/local-images.values.yaml` switches back to locally built images for `deploy.sh` and CI. `deploy.sh` now refuses to touch a namespace Argo CD manages, so Helm and Argo CD never fight over the same objects.
- **Release management:** `release.yml` runs after each successful CI on `main`. It checks the signed build provenance of both image digests (built by `ci.yml`, from that commit, on `main`), then opens a "Released … to dev." PR. It skips commits that didn't change `Backend/` or `Frontend/`, which also stops it from looping on its own merges. Running it by hand for staging copies dev's exact digests into a promotion PR. Rolling back means reverting that PR's commit.
- **New CI job:** `Argo CD sync` installs Argo CD in Kind and has it sync both environments from the commit under test. It waits for Synced, Healthy and a passed smoke test, then makes changes by hand (scales a Deployment, deletes a Service) and checks that Argo CD reverts them. `publish` now waits for this job too.
- **Docs:** README has a new section 7, sections 5 and 6 are updated, and `DOCUMENTATION.md` has a new row.

**What you need to do:**
1. Copy the three attached files into `.github/workflows/` and `.github/scripts/`.
2. Turn on *Settings → Actions → General → Allow GitHub Actions to create and approve pull requests*.
3. Add `Argo CD sync` to the required checks in your ruleset.
4. Make the two GHCR packages public, or the Kind node will need a pull secret to download the images.
5. The environments will only work after the first release PR. The images currently on `main` predate `/health/live` and the runtime frontend config, so the environment files start empty. After you merge `dev` into `main`, merge the bot's PR, then run the release workflow for staging.

**Things to know for the grading:**
- Release PRs go straight to `main`, the branch Argo CD follows, not through `dev`. Your usual `main` → `dev` back-merge picks them up.
- Chart changes reach dev and staging in the same merge. Only the images go through dev first.

Because the bot's PRs don't trigger CI on their own, `release.yml` starts CI on each release branch itself. I'm fairly but not fully sure those runs count toward the PR's required checks. Two other things could make the first runs fail and need a fix: Argo CD fetching a PR's merge commit by its SHA, and the exact flags used to verify the provenance.

**Checks:** actionlint and shellcheck passed. A dry run of the yq/sed edits behaved as intended. The Application and project manifests validated against the Argo CD schemas. I couldn't run `helm` here because its download host is blocked in my workspace. I also tried to download and run a kustomize binary to test-build the install folder, and an automatic safety check blocked it. If you want that check, ask me again and name it; otherwise `install-argocd.sh` in CI will be the first real test.

---

## Turn 2

### User Prompt

> *(The full GitHub Actions log of the `Argo CD sync` job for PR #59, run at 14:02–14:06 UTC. Abridged here; key lines:)*
>
> ```text
> install.yaml: OK
> == Installing Argo CD v3.6.6 (kind-pocketadvisor/argocd)
> ...
> Argo CD v3.6.6 is running in kind-pocketadvisor/argocd.
> application.argoproj.io/pocketadvisor-dev created
> application.argoproj.io/pocketadvisor-staging created
> appproject.argoproj.io/pocketadvisor created
> 14:04:59 pocketadvisor-dev: sync=Unknown health=Unknown operation=none revision=?
> 14:05:09 pocketadvisor-dev: sync=OutOfSync health=Missing operation=Running revision=61af537a… InvalidSpecError: Application referencing project pocketadvisor which does not exist. Retrying attempt #1 at 2026-12-13T14:05:18Z.
> 14:05:29 pocketadvisor-dev: sync=Synced health=Progressing operation=Running revision=? Retrying operation. Attempt #1
> 14:05:50 pocketadvisor-dev: sync=Synced health=Healthy operation=Running … waiting for completion of hook /Pod/pocketadvisor-smoke-test
> 14:06:00 pocketadvisor-dev: sync=Synced health=Healthy operation=Succeeded … successfully synced (no more tasks)
> pocketadvisor-staging is Synced and Healthy at 61af537a…; the last sync and its smoke test succeeded.
> API http://pocketadvisor-api:8080/health: Healthy
> config.js points to http://localhost:5300/api
> Both environments run the candidate images and report Healthy.
> deployment.apps/pocketadvisor-web scaled
> Argo CD scaled staging web back to the 2 replicas of Git.
> service "pocketadvisor-web" deleted from pocketadvisor-dev namespace
> Argo CD recreated the deleted dev web Service.
> Allowed kinds: Deployment StatefulSet Service Pod NetworkPolicy
> Post job cleanup.
> Error response from daemon: No such container: kind-registry
> ```

### Assistant Thinking

The job passed, and it confirmed the open uncertainties (fetching the PR merge commit by SHA, PostSync hook, kept hook pod, self-heal). But the first dev sync failed because the CI loop applied the Applications (alphabetical file order) before `project.yaml`; only the retry policy saved it. The root Application has the same race. Added `argocd.argoproj.io/sync-wave: "-1"` to `deploy/argocd/apps/project.yaml` (the repo was already committed on `feature/argocd-gitops`); the `ci.yml` change had to be given as a snippet.

### Assistant Response

The `Argo CD sync` job passed, and it settles the three things I wasn't sure about:

- **Argo CD can fetch the PR merge commit.** It synced the PR #59 merge commit `61af537` directly by its SHA.
- **The PostSync smoke test works and its pod is kept.** Argo CD waited for the hook ("waiting for completion of hook /Pod/pocketadvisor-smoke-test"), and `kubectl logs` printed the result afterwards.
- **Self-heal works fast.** The scaled-up staging web was back at 2 replicas within about 3 s, and the deleted dev Service was recreated within about 3 s. Both apps then synced again with the smoke test passing.

The `No such container: kind-registry` line during cleanup is harmless; it's kind-action's normal cleanup output.

**One real bug the log shows.** The first sync of dev failed at 14:05:09 with `InvalidSpecError: Application referencing project pocketadvisor which does not exist`. It only passed because the retry policy kicked in 10 s later. The cause is file order: the CI loop applies `deploy/argocd/apps/*.yaml` alphabetically, so the two Applications are created before `project.yaml`. The root Application on a real cluster has the same race.

I've fixed the root-Application side in your working copy, uncommitted. `deploy/argocd/apps/project.yaml` now has `argocd.argoproj.io/sync-wave: "-1"`, so Argo CD creates the project before the Applications.

The CI side needs a one-line change in `ci.yml`, which I still can't write to. In the "Create the Applications for this commit" step, change the loop to:

```bash
for file in deploy/argocd/apps/project.yaml deploy/argocd/apps/pocketadvisor-*.yaml; do
```

After both changes, the next run should go straight from `OutOfSync` to `Synced`, with no `Retrying attempt #1` line.

---

## Turn 3

### User Prompt

> https://github.com/CodeCameleon/PocketAdvisor/actions/runs/49120110009/job/151099834989?pr=59
>
> Please check if everything run correctly.

### Assistant Thinking

Fetched the job page (first try rate-limited, second worked): it only shows the summary (Argo CD sync, succeeded, 2 min 45 s, no annotations); step logs need a sign-in. Confirmed on the device that commit `3e76750` on `feature/argocd-gitops` contains both fixes (the `ci.yml` loop order and the sync-wave annotation).

### Assistant Response

The job passed, but I couldn't check the steps themselves. From the link I can only see the summary: **Argo CD sync** succeeded in 2 min 45 s, with no error or warning annotations. The step logs need a GitHub sign-in, so I can't tell whether the project-ordering fix worked.

The fix itself is on your branch in commit `3e76750`, which this run should have tested:
- `ci.yml` now applies `project.yaml` before `pocketadvisor-*.yaml`.
- `deploy/argocd/apps/project.yaml` has the `sync-wave: "-1"` annotation.

It probably worked: the job took 2 min 45 s, against roughly 3 min 15 s for the last one, which had the 10-second retry in it. To be sure, open the **"Wait for both environments"** step and paste me its lines. It's fixed if:
- no line says `InvalidSpecError … project pocketadvisor which does not exist`
- no line says `Retrying attempt #1`
- dev goes straight from `sync=Unknown` / `OutOfSync` to `Synced` → `Healthy` → `Succeeded`.

The last two steps should end the same as before: "Argo CD scaled staging web back…", "…recreated the deleted dev web Service.", and `Allowed kinds: Deployment StatefulSet Service Pod NetworkPolicy`. If that step looks right, the GitOps part is ready to merge.

---

## Turn 4

### User Prompt

> ```text
> Run bash deploy/scripts/wait-for-app.sh pocketadvisor-dev "${GITHUB_SHA}" 900
> 14:17:51 pocketadvisor-dev: sync=? health=? operation=none revision=? 
> 14:17:56 pocketadvisor-dev: sync=Synced health=Progressing operation=Running revision=8806f29c158ecba8edd0beffd56721c5d88d014b waiting for healthy state of apps/Deployment/pocketadvisor-api and 2 more resources
> 14:18:06 pocketadvisor-dev: sync=Synced health=Progressing operation=Running revision=8806f29c158ecba8edd0beffd56721c5d88d014b waiting for healthy state of apps/Deployment/pocketadvisor-api
> 14:18:16 pocketadvisor-dev: sync=Synced health=Healthy operation=Running revision=8806f29c158ecba8edd0beffd56721c5d88d014b waiting for completion of hook /Pod/pocketadvisor-smoke-test
> 14:18:26 pocketadvisor-dev: sync=Synced health=Healthy operation=Succeeded revision=8806f29c158ecba8edd0beffd56721c5d88d014b successfully synced (no more tasks)
> pocketadvisor-dev is Synced and Healthy at 8806f29c158ecba8edd0beffd56721c5d88d014b; the last sync and its smoke test succeeded.
> 14:18:26 pocketadvisor-staging: sync=Synced health=Healthy operation=Succeeded revision=8806f29c158ecba8edd0beffd56721c5d88d014b successfully synced (no more tasks)
> pocketadvisor-staging is Synced and Healthy at 8806f29c158ecba8edd0beffd56721c5d88d014b; the last sync and its smoke test succeeded.
> ```

### Assistant Response

The ordering fix worked: dev no longer fails its first sync on the missing project. The project now exists before the Applications reference it, so the first sync went straight through with no `InvalidSpecError` and no retry:

- **14:17:56:** dev was already `Synced` at `8806f29…`, the commit under test, and was waiting for the workloads.
- **14:18:16:** `Healthy`, after which the PostSync smoke test ran.
- **14:18:26:** `Succeeded`.
- **Staging** was already `Synced`, `Healthy` and `Succeeded` at the same commit by the time the script checked it.

From creating the Applications to a passed smoke test took about 35 seconds, down from about 60 in the earlier run. Together with the job's overall success and the self-heal checks from before, everything ran correctly.

Before or right after you merge PR #59 to `main`, three things are still open:
1. Add `Argo CD sync` to the required checks in the ruleset.
2. Turn on the Actions setting that lets workflows create pull requests (Settings → Actions → General → Workflow permissions).
3. Make the two GHCR packages public, or give the Kind node a pull secret, so it can download the images.

After the merge, `release.yml` should open the first "Released … to dev." PR by itself. That will be the first real test of the provenance check and of whether CI started on the bot's branch fills in the PR's required checks.

---

## Turn 5

### User Prompt

> Export

### Assistant Response

Exported to `Prompts/argocd-gitops-delivery.md`.
