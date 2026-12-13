# Postmortem: requests hang on the old pod after a rollback

| | |
|---|---|
| Date | 2026-12-13 |
| Status | Closed. Mitigated the same day; the lasting control is in CI. |
| Environment | `dev` of the throwaway Kind cluster of the `kind-deploy` CI job. No real user was affected. |
| Detected by | The CI run of the push of PR #59 (Argo CD delivery) to `dev`, step "Switch dev to another version, then roll it back". |
| Author | Molnár Gábor Ádám, with an AI assistant (transcript: [Prompts/rollout-connection-draining.md](../../Prompts/rollout-connection-draining.md)). |

This postmortem is blameless: it is about how the system and the checks allowed the problem, not about who wrote which line. Times are Central European Time; the CI log shows them in UTC (one hour earlier).

## Summary

After a successful `helm rollback` of `dev`, the next request to the API through the NodePort did not get an answer for 10 seconds, and the health check of the CI step failed on its timeout without a message. `kubectl rollout status` had already reported the rollback as finished. The request had been routed to the API pod that was being shut down. The same can happen to a user during every release and every rollback, not only in CI: the CI check was simply the first request that happened to arrive in that moment.

## Impact

- **Users:** none, because `dev` in CI has no users. The same mechanism applied to every environment installed with the chart, so in a used environment some requests during each release or rollback could hang for seconds or fail.
- **Delivery:** the CI run of `dev` failed, so `dev` could not be released until the fix was merged, about 40 minutes later.
- **SLO:** no budget was spent (no real traffic), but a request that hangs is a failure of both the latency and the availability SLO ([OBSERVABILITY.md 5](../OBSERVABILITY.md#5-slis-and-slos)).

## Timeline

| Time | Event |
|---|---|
| 15:30 | PR #59 merged to `dev`; CI starts. |
| 15:35:18 | `helm rollback` of `dev` succeeds and `kubectl rollout status` reports the rollout as finished. The events show the old (`-next`) API pod being killed at the same moment. |
| 15:35:18 | The health check sends `GET /health` through the NodePort. |
| 15:35:28 | The request times out after its `--max-time 10`. The step fails with exit code 1 and no message, because the `curl` had `--silent` without `--show-error`. |
| ~15:40 | Investigation from the job log: the only silent command is the last `curl`, and the 10.1-second gap matches its timeout exactly. The pod events place the termination of the old pod at the start of the request. |
| 15:46 | Mitigation in CI: the health check retries for up to 60 s and reports why it failed (commit `4b67ad4`). |
| 15:48 | Fix in the chart: a `preStop` sleep (connection draining) and a longer termination grace period for the API and web pods (`63928fc`). |
| ~15:55 | The new negative control of the chart check fails: `helm lint` accepts an invalid pair of values, because a template `fail` does not fail in lint mode. |
| 15:59 | The chart computes the grace period from two values instead (`drainSeconds` + `shutdownSeconds`), so an invalid pair cannot be set, and the schema checks both (`8a00768`). |
| 16:13 | PR #60 merged. CI on `dev` passes. |

## Cause

A pod that is being deleted is removed from the Service endpoints, and kube-proxy updates its rules, *a moment after* the deletion starts. In that moment the pod already received SIGTERM and stops accepting work, while the node still routes new connections to it. `rollout status` only tells that the Deployment controller is done; it says nothing about the routing. Without a drain period, every replacement of a pod (a release, a rollback, a node drain) has such a window.

## Contributing factors

- **The check assumed that a finished rollout means a finished switch of traffic.** The forward switch passed only because no pod was terminating at the moment of its check, so the problem was intermittent.
- **The check failed without a message** (`--silent` without `--show-error`), which turned a precise symptom into an exit code.
- **Nothing measured requests during a rollout.** The checks before and after a rollout were single requests at moments when no pod was shutting down. Only a continuous load across the rollout would have shown the window directly.
- **A guard that cannot fire.** The first fix used a template `fail` to reject a drain longer than the grace period. In `helm lint`, `fail` does not fail, so the guard looked like protection but was not. The negative control of CI found this before the merge.

## What went well

- The CI job created the conditions of a real release (a rolling update and a rollback on a cluster) on every push, so the window was found without users.
- The job log kept enough (timestamps, pod events) to find the cause without reproducing it.
- The negative controls of the chart check caught the guard that could not fire.

## Actions

Every action has a result that can be checked, and the checks run on every push.

| Action | Owner | Check | Status |
|---|---|---|---|
| Drain the API and web pods before they stop (`preStop` sleep of `rollout.drainSeconds`, grace period = drain + `rollout.shutdownSeconds`). | Ádám | The rendered pods in the `chart-lint` job; `values.schema.json` rejects invalid values (negative control). | Done (PR #60) |
| Health checks after a rollout retry for a bounded time and say why they failed. | Ádám | The `kind-deploy` job. | Done (PR #60) |
| Run a load test across the release and the rollback, with the SLO thresholds, so a request that hangs or fails on a terminating pod fails CI. | Ádám | `kind-deploy`, step "Switch dev to another version, then roll it back", profile `release` ([README 10.1](../../README.md#101-load-tests)). The step also fails if the load did not cover the rollback. | Done (`feature/reliability`) |
| Measure the effect of losing the database pod under load, and require the baseline to pass again afterwards. | Ádám | `kind-deploy`, step "Lose the database pod under load, then check the recovery". | Done (`feature/reliability`) |

## Lessons

- A finished rollout is a statement about the controller, not about the users. Evidence of a working release is requests that succeed during and after it.
- A check that can never fail is worse than no check, because it is trusted. A negative control that is expected to fail is how to know that a check can.
