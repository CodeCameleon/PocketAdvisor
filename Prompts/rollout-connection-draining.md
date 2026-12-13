# Kind Rollback Health Check Fix and Rollout Connection Draining

**Date:** 2026-12-13

---

## Turn 1

### User Prompt

> [Attached: the GitHub Actions log of the failed "Kind deployment" job]
> The Kind deployment faild on the dev push.

### Assistant Thinking

Read the full job log. Every step up to and including the dev and staging installs, `helm test`, the CSP checks and the demo-login check passed. The failure was in "Switch dev to another version, then roll it back": the switch to `-next` passed, `helm rollback` and `kubectl rollout status` succeeded at 14:35:18.28, then the step exited with code 1 at 14:35:28.39 without any message.

Inspected `.github/workflows/ci.yml` and the health check code in the repo. The only silent command after the rollback is the last line of `expect_version`: `curl --fail --silent --max-time 10 http://localhost:5300/health` (no `--show-error`, no echo on failure). The 10.1-second gap matches its `--max-time 10` exactly.

The pod events show the old `-next` API pod (`pocketadvisor-api-567cfd49c8-nvlgf`) being killed at ~14:35:18, the same moment the curl started. A finished rollout does not mean the NodePort routes only to the new pods yet, so the request most likely hung on the terminating pod. The forward switch passed because no pod was terminating at the moment of that check. The `/health` endpoint itself (database check, 3 s timeout) was not the problem.

### Assistant Response

The deployment itself worked. The failure is a timing race in the CI test that runs after the rollback, and I've fixed the workflow so the test waits it out.

**What happened**

- Both environments installed fine. Dev and staging passed their `helm test`, and the CSP and demo-login checks passed.
- The step "Switch dev to another version, then roll it back" also did most of its job. It upgraded dev to `-next`, confirmed it was healthy, and rolled back to revision 1 ("Rollback was a success", "successfully rolled out").
- Then it ran `expect_version "${APP_VERSION}"`. The image check passed, but the final `curl --fail --silent --max-time 10 http://localhost:5300/health` hung. The rollout finished at 14:35:18.28 and the step failed at 14:35:28.39, which is exactly the 10-second curl timeout. No error message appeared because that curl has no `--show-error` and nothing prints on failure.

**Why it hung**

The events show the old `-next` API pod (`pocketadvisor-api-567cfd49c8-nvlgf`) being killed at about 14:35:18, the same moment the curl started. `rollout status` only means the Deployment controller has finished. It doesn't mean the NodePort is already routing only to the new pod. The first request most likely went to the pod that was shutting down and hung there.

The forward switch to `-next` passed because no pod was being terminated at the moment of that check. The race only bites on whichever check runs while an old pod is shutting down, so it's intermittent rather than a bug in the app.

**The fix** (in `.github/workflows/ci.yml`, inside `expect_version`)

The health check now retries: up to 30 tries, 2 seconds apart, each with a 5-second timeout. If dev still isn't Healthy after that, it fails with a clear message. This is the same pattern as the `wait_healthy` function in your next step, so the workflow stays consistent. The YAML still parses. I haven't committed anything; the change is in your working tree.

```bash
# A finished rollout does not mean the NodePort already routes only to the new pods:
# the old pod is still terminating, so a request can hang on it. Retry for a while.
for _ in $(seq 1 30); do
  if [ "$(curl --silent --max-time 5 http://localhost:5300/health || true)" = "Healthy" ]; then
    echo "dev runs $1 and reports Healthy."
    return 0
  fi
  sleep 2
done
echo "dev runs $1 but did not report Healthy within 60 seconds." >&2
exit 1
```

**Something to consider for the grade**

The retry makes CI reliable, but it hides one real problem: during a rolling update or rollback, a few user requests can still hang on the pod that is shutting down. The usual fix is to make the API pod wait a few seconds before it stops, so traffic moves to the new pod first. That means adding a short `preStop` sleep (e.g. 5s) to the API container in the Helm chart, with a `terminationGracePeriodSeconds` longer than that sleep. It would make the zero-downtime claim for "version switching and rollback" stronger. Want me to add it to the chart?

---

## Turn 2

### User Prompt

> Yes, also a new branch for all this.

### Assistant Thinking

Created the branch `fix/rollout-connection-draining` from `dev` with `git switch -c`, carrying over the uncommitted `ci.yml` change. Read `api-deployment.yaml`, `web-deployment.yaml`, `values.yaml`, `values.schema.json` (`additionalProperties: false` everywhere, so new values need schema entries) and the CI lint / kubeconform / negative-control steps.

Design choices:
- Apply draining to both the API and the web pods, because both are reached through NodePorts during rolling updates.
- Use the native Kubernetes `preStop.sleep` action: the ASP.NET image may not include a shell, and the cluster and kubeconform target Kubernetes 1.37.
- Make the values configurable under `rollout`, render the hook only when `drainSeconds > 0`, and add a template guard that the grace period is greater than the drain.

Helm could not be downloaded in either sandbox (`get.helm.sh` blocked), so only YAML/JSON parsing and a manual check of the template output were possible.

### Assistant Response

I've created a new branch, `fix/rollout-connection-draining`, from `dev`, and all the changes are on it, uncommitted as your project rules require. I couldn't run `helm lint` or `helm template` here because the Helm download is blocked in both sandboxes. The YAML and JSON parse, and I checked the template output by hand, but CI's lint and kubeconform step will be the first real check.

**Chart changes (API and web pods)**
- **Connection draining:** a pod that is being replaced now keeps serving for 5 seconds before it stops (a `preStop` sleep). That gives Kubernetes time to stop sending it traffic first, so requests during a release or rollback don't hang. I used Kubernetes' built-in sleep, which doesn't need a shell, because the ASP.NET image may not include one.
- **Shutdown time:** each pod gets 30 seconds in total to stop, so after the 5-second drain ASP.NET and nginx have about 25 seconds to finish the requests already in progress.
- **Settings:** both values are new settings under `rollout` (`drainSeconds: 5` and `terminationGracePeriodSeconds: 30`), with a comment in `values.yaml` explaining each.
- **Validation:** `values.schema.json` now checks both values. The template refuses to render if the total shutdown time isn't longer than the drain.

```yaml
{{- define "pocketadvisor.drainLifecycle" -}}
{{- if gt (int .Values.rollout.drainSeconds) 0 -}}
lifecycle:
  preStop:
    sleep:
      seconds: {{ int .Values.rollout.drainSeconds }}
{{- end -}}
{{- end -}}
```

**CI changes (`ci.yml`)**
- The `expect_version` health check now retries for up to 60 seconds and fails with a clear message (the fix from before).
- The "schema rejects invalid values" step now also tries `rollout.drainSeconds=30` (equal to the shutdown time) and `rollout.drainSeconds=-1`, and expects `helm lint` to reject both.

`ci.yml` was already staged before I made the branch, and the chart files are unstaged, so check `git status` before you commit.

---

## Turn 3

### User Prompt

> Run values=deploy/environments/dev/values.yaml
> Rejected as expected: api.replicas=2
> Rejected as expected: api.publicUrl=http://localhost:5300/
> Rejected as expected: api.environment=Test
> Rejected as expected: api.image.digest=sha256:123
> Rejected as expected: web.service.nodePort=8080
> helm lint accepted the invalid value rollout.drainSeconds=30.
> Error: Process completed with exit code 1.

### Assistant Thinking

`helm lint` renders templates in lint mode, where (as far as I remember from Helm's source) `fail` only logs `[INFO] Fail: …` and does not return an error, so the template guard can never reject a value during lint. JSON Schema cannot compare two fields, so instead of checking the pair the chart should compute it: replace `terminationGracePeriodSeconds` with `shutdownSeconds` and render the grace period as `drainSeconds + shutdownSeconds`. Both negative controls then become plain schema violations. Helm was still unavailable, so the claim about lint mode could not be confirmed here.

### Assistant Response

I've fixed it on `fix/rollout-connection-draining`. The check failed because of a mistake in my design: `helm lint` runs templates in "lint mode", where `fail` only prints an `[INFO] Fail:` line and doesn't fail the lint. So my template guard could never reject `rollout.drainSeconds=30`. That message comes from Helm's source as I remember it; I couldn't confirm it here because Helm still isn't available in this sandbox.

Instead of checking the two values against each other, the chart now makes a bad pair impossible to set:

- **`rollout.terminationGracePeriodSeconds` is gone.** It's replaced by `rollout.shutdownSeconds: 25`, the time the process gets to stop after the drain.
- **The chart computes the grace period** as `drainSeconds + shutdownSeconds`, so it's still 30 seconds. The drain can no longer use up the shutdown time, and the `fail` guard is removed.
- **The schema now does all the checking:** `drainSeconds` must be 0–60 and `shutdownSeconds` 1–240. `helm lint` does enforce the schema, as the other rejected values in your log show.
- **The negative control now tests** `rollout.drainSeconds=-1` and `rollout.shutdownSeconds=0`. Both are plain schema violations, so `helm lint` should reject them.

```yaml
{{- define "pocketadvisor.terminationGracePeriodSeconds" -}}
{{- add (int .Values.rollout.drainSeconds) (int .Values.rollout.shutdownSeconds) -}}
{{- end -}}
```

The YAML and JSON parse, and nothing else in the repo uses the old setting name. The next CI run is the real check.

---

## Turn 4

### User Prompt

> Export

### Assistant Response

Exported to `Prompts/rollout-connection-draining.md`.
