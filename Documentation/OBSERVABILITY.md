# PocketAdvisor — Observability and SRE

This document is the measurement contract of PocketAdvisor: which signals the API produces, what each of them proves and what it does not, how the SLIs are computed from them, which objectives they are held to, and what to do when an alert fires. The files it describes are code: `deploy/observability` holds the Prometheus, Loki, Alloy and Grafana configuration, `Backend/PocketAdvisor.WebApplication/Telemetry` and `Extensions/TelemetryExtensions.cs` the instrumentation. How to start the stack is in [README section 8](../README.md#8-observability).

A green signal is only as good as the sentence it proves. "The metrics endpoint answers" is not "the users can work", so every signal below is listed with its claim.

## Table of Contents

1. [The two paths](#1-the-two-paths)
2. [Signals](#2-signals)
3. [The measurement contract](#3-the-measurement-contract)
4. [Recording rules](#4-recording-rules)
5. [SLIs and SLOs](#5-slis-and-slos)
6. [Dashboards](#6-dashboards)
7. [Alerts and runbooks](#7-alerts-and-runbooks)
8. [Evidence](#8-evidence)
9. [Investigating with an AI assistant](#9-investigating-with-an-ai-assistant)
10. [Limits](#10-limits)

---

## 1. The two paths

The request of a user and the observations about it travel on two different paths. If the second one breaks, the first one can keep working unseen; if the first one breaks, the second one is what shows it.

```
Request path:      browser ── web (nginx) ── api:8080 ── PostgreSQL
                                                │  └──── Frankfurter API, Resend API
Observation path:                               │
  metrics:   api:9464/metrics ◄── scrape every 15 s ── Prometheus ── rules ── Grafana
  logs:      api stdout (JSON) ── Docker ── Alloy ── Loki ─────────────────── Grafana
```

| Component | Its job here | What it does not ensure |
|---|---|---|
| OpenTelemetry .NET in the API | Collects the built-in meters of ASP.NET Core, Kestrel, `HttpClient` and the .NET runtime, plus the application's own meter, and serves them in the Prometheus text format. | It only exports what is instrumented: a failure that does not reach a counter is not in the metrics. |
| Prometheus | Scrapes the API, stores the series for 35 days, evaluates the SLI recording rules and the alerts. | `up = 1` only proves the last scrape. It does not send notifications (see [10](#10-limits)). |
| Alloy | Reads the output of the `api`, `web` and `db` containers through the Docker API, extracts the level, and ships the lines to Loki. | It does not create log events that the application did not write. |
| Loki | Stores the logs for 7 days and answers LogQL queries. | Its retention is not a backup of the logs. |
| Grafana | Shows the dashboards and lets Explore query both data sources. | A green panel does not prove fresh data: its query, its time window and the scrape decide that. |

There is no trace backend (Tempo) and no Alertmanager. The API is a single service whose only outgoing calls are already measured by the `HttpClient` metrics, and every log event of a request carries its W3C trace ID, so a trace backend would not answer a question the current signals cannot. A new component is added when there is a question without evidence, not in advance.

## 2. Signals

### 2.1 Metrics

The names are the ones Prometheus stores (the exporter turns `http.server.request.duration` with unit `s` into `http_server_request_duration_seconds`, and appends `_total` to counters).

| Metric | Type | Labels used | Source | Question it answers |
|---|---|---|---|---|
| `http_server_request_duration_seconds` (`_bucket`, `_count`, `_sum`) | histogram, seconds | `http_route`, `http_request_method`, `http_response_status_code`, `error_type`, `le` | ASP.NET Core hosting | How many requests, which of them failed, how long they took in the API (RED). |
| `http_server_active_requests` | gauge | `http_request_method` | ASP.NET Core hosting | How many requests are in flight right now (saturation). |
| `kestrel_active_connections` | gauge | | Kestrel | How many connections the server holds. |
| `aspnetcore_rate_limiting_requests_total` | counter | `aspnetcore_rate_limiting_policy`, `aspnetcore_rate_limiting_result` | ASP.NET Core rate limiting | How many requests the rate limiter let through or rejected (429). |
| `http_client_request_duration_seconds` | histogram, seconds | `server_address`, `http_response_status_code`, `error_type` | `HttpClient` | How the dependencies (Frankfurter, Resend) answer. |
| `dotnet_process_cpu_time_seconds_total` | counter, seconds | `cpu_mode` | .NET runtime | CPU utilization of the process. |
| `dotnet_process_memory_working_set_bytes` | gauge, bytes | | .NET runtime | Memory of the process, against the container limit. |
| `dotnet_thread_pool_queue_length` | gauge | | .NET runtime | Work waiting for a thread: saturation even when the CPU is not busy. |
| `dotnet_gc_collections_total` | counter | `gc_heap_generation` | .NET runtime | Garbage collection pressure. |
| `pocketadvisor_exchange_rate_updates_total` | counter | `outcome` (`success`, `failure`) | `ExchangeRateMetrics` | How the background worker's updates end. |
| `pocketadvisor_exchange_rate_last_success_timestamp_seconds` | gauge, Unix seconds | | `ExchangeRateMetrics` | When the worker last stored the rates successfully. |
| `target_info` | gauge (always 1) | `service_name`, `service_version`, `service_instance_id` | OpenTelemetry resource | Which version runs. |
| `up` | gauge (0 or 1) | `job`, `instance` | Prometheus | Whether the last scrape worked. |

A counter is a running total, so its raw value says nothing about the current traffic: the queries always take its `rate()` per series first and only then `sum()` it, so the restart of the API (a counter reset) is handled per series.

### 2.2 Labels and cardinality

Every new combination of label values is a new series, so a label is a capacity decision:

- **Route template, not path.** `http_route` is the route template of the matched endpoint (`api/accounts/{id:guid}`), never the requested path (`api/accounts/3f2b...`). The number of routes is fixed by the code, so the series stay bounded. A request that matched no endpoint has no route at all, so a scanner trying random paths cannot create series. An integration test fails if a GUID ever appears in a route label.
- **No user, request or trace ID in a label.** They belong to the logs, where each event can carry them.
- **Status code, not status text.** At most a few dozen values.
- **Both outcomes of the worker exist from the start.** `pocketadvisor_exchange_rate_updates_total{outcome="failure"}` is 0 before the first failure instead of missing, so "no failure yet" and "no data" are not the same answer.
- **The scrape requests are not counted.** They are not user requests, and the scraping every 15 seconds would dilute the traffic.

### 2.3 The metrics port

The metrics are served on their own port, `9464` (`Telemetry:MetricsPort`), and nowhere else:

- The API port `8080` answers `/metrics` with 404, and the metrics port answers everything except `/metrics` with 404, so neither the API nor the metrics can be reached through the other port.
- The decision is made on the local port of the connection, which a client cannot fake. Routing on the `Host` header (`RequireHost("*:9464")`) could be bypassed by sending `Host: x:9464` to the API port.
- The image listens on both ports (`ASPNETCORE_HTTP_PORTS="8080;9464"`). Compose publishes `9464` on the loopback interface only, Prometheus reaches it as `api:9464` inside the Compose network, and in Kubernetes only the pod declares it (port `metrics`): no Service exposes it.
- The metrics reveal the routes, the versions and the traffic of the API, which is why they are not public. They contain no user data.

### 2.4 Logs

The API writes one JSON object per line to its standard output (`Logging:Console:FormatterName = json`), with UTC timestamps and the logging scopes:

```json
{"Timestamp":"2026-12-13T17:42:05.318Z","EventId":1,"LogLevel":"Information",
 "Category":"PocketAdvisor.WebApplication.Middlewares.RequestLoggingMiddleware",
 "Message":"HTTP PATCH api/accounts/{id:guid}/name responded 204 in 12.4 ms. TraceId: 4bf92f3577b34da6a3ce929d0e0e4736",
 "State":{"Method":"PATCH","Route":"api/accounts/{id:guid}/name","StatusCode":204,"DurationMs":12.4,
          "TraceId":"4bf92f3577b34da6a3ce929d0e0e4736","{OriginalFormat}":"HTTP {Method} {Route} ..."},
 "Scopes":[{"SpanId":"00f067aa0ba902b7","TraceId":"4bf92f3577b34da6a3ce929d0e0e4736","ParentId":"0000000000000000"}, ...]}
```

- **One event per request.** `RequestLoggingMiddleware` writes `HttpRequestCompleted` with the method, the route template, the final status code (it runs before the exception handling, so a 500 is logged as 500), the duration in the API and the trace ID. The health checks are logged at the Debug level only, because the probes call them every few seconds. The request logs of ASP.NET Core itself are switched off (`Microsoft.AspNetCore: Warning`), so a request is not logged twice.
- **What is not logged.** The requested path, its identifiers, the query string (password reset and verification tokens), the headers and the bodies never reach the request log. A unit test checks that neither an identifier of the path nor a value of the query string appears in the event.
- **Correlation.** The trace ID of the request is in `State.TraceId` and in the first scope of every other event of the same request (`Scopes[0].TraceId`). A problem details response carries it too, in its `traceId` field (`00-<trace ID>-<span ID>-00`), so a user's error report leads to the log events of exactly that request:

  ```logql
  {service="api"} | trace_id="4bf92f3577b34da6a3ce929d0e0e4736"
  ```

  Alloy copies the trace ID of every API event (from `State.TraceId`, or else from `Scopes[0].TraceId`) into the `trace_id` structured metadata, because the `json` parser of LogQL skips arrays such as `Scopes`.

- **Labels in Loki.** `service` (`api`, `web`, `db`), `environment` and, for the API, `level`. Each has a handful of values. The trace ID and the category are kept as structured metadata, searchable without creating a stream per request.
- **Two timestamps.** `Timestamp` in the JSON is when the API wrote the event; the Loki timestamp is when Docker received the line. They normally differ by milliseconds. For an incident timeline, order the events by the JSON `Timestamp`.
- **Retention.** 7 days in Loki (`limits_config.retention_period`).

## 3. The measurement contract

| | Availability | Latency | Freshness of the exchange rates |
|---|---|---|---|
| **Event** | A finished HTTP request to the API. | A finished HTTP request to the API. | A rule evaluation (every 15 s) while the API is scraped. |
| **Eligible** | Requests routed to an API endpoint: `http_route` starts with `api/`, whatever the user, the method or the status. | Same as availability. | Evaluations in which the time of the last successful update is known. |
| **Good** | The status code is not 5xx. 4xx answers (validation, authentication, not found, 429) are the API doing its job. | The request took at most 0.5 s in the API. | The last successful update is at most 12 hours old (two refresh intervals of the worker). |
| **Bad** | 5xx, including an unhandled exception that the middleware turns into 500. | Longer than 0.5 s. | Older than 12 hours. |
| **Measured at** | The ASP.NET Core hosting layer, inside the API process: `http_server_request_duration_seconds_count`. | The same histogram, its cumulative `le="0.5"` bucket. | `pocketadvisor_exchange_rate_last_success_timestamp_seconds`, reported by the worker. |
| **Unit and windows** | Ratio; 5 m, 30 m, 1 h, 6 h for the alerts, 30 days (rolling) for the SLO. | Same. | Ratio of evaluations; 30 days (rolling). |
| **Excluded, and why** | `/health` and `/health/live`: infrastructure, called by the probes every few seconds, and successful ones would dilute the ratio. `/metrics`: not counted at all. Unmatched paths: not an operation of the API. | Same. | Evaluations without data (API down, no success since the start). The scrape alerts cover those. |
| **Does not prove** | That the answer was correct, that the browser got it (network, nginx and CORS are outside), or anything while the API is not scraped. | The time the user waited: the network, nginx and the browser come on top. | That the rates themselves are right: only that the worker stored what the source returned. |

What a query can return is part of the contract too:

| Result | Meaning | Next question |
|---|---|---|
| A ratio of 0 | There was eligible traffic in the window and none of it was bad. The missing 5xx series counts as 0 only when there was traffic. | — |
| No value | No eligible request in the window, or no data reached Prometheus. No traffic is neither 0% nor 100% errors, so the rules give no value instead of a fake one. | Is `up` 1? Is `pocketadvisor:http_requests:rate5m` 0? |
| `up = 0` | The last scrape failed: the API is down, or the path to `api:9464` is broken. | The *Targets* page of Prometheus shows the error. |
| No `up` series | Prometheus has no target for the API at all. | The scrape configuration. |

A definition is changed in a reviewed commit that changes the rule, its test and this table together. Excluding a failing route afterwards to improve the number is not a definition change but a measurement error. A change also breaks the comparability of the 30-day window: the SLO starts over from the change.

## 4. Recording rules

`deploy/observability/prometheus/rules/pocketadvisor.rules.yml` computes the SLIs once, so the alerts and the dashboards use the same numbers:

| Series | Meaning |
|---|---|
| `pocketadvisor:slo_<sli>:objective`, `pocketadvisor:slo_<sli>:threshold_seconds` | The objectives and thresholds, in one place. |
| `pocketadvisor:http_requests:rate5m`, `:increase1h`, `:increase6h` | Eligible traffic. |
| `pocketadvisor:sli_availability_errors:ratio_rate<window>` | Share of eligible requests answered with 5xx (5m, 30m, 1h, 6h, 30d). |
| `pocketadvisor:sli_latency_slow:ratio_rate<window>` | Share of eligible requests slower than 0.5 s (same windows). |
| `pocketadvisor:exchange_rates:age_seconds`, `pocketadvisor:sli_freshness:good`, `pocketadvisor:sli_freshness_good:ratio_30d` | Age of the rates, whether it is within the threshold, and the share of good evaluations in 30 days. |
| `pocketadvisor:slo_<sli>:error_budget_remaining` | 1 − (bad ratio in 30 days / allowed bad ratio): 1 is an untouched budget, 0 a just-met objective, below 0 a missed one. |

## 5. SLIs and SLOs

| SLI | SLO (rolling 30 days) | Error budget |
|---|---|---|
| Availability | 99.5% of the eligible requests are not answered with 5xx. | 0.5% of the eligible requests. With 2,000 requests in 30 days, 10 may fail. |
| Latency | 99% of the eligible requests take at most 0.5 s in the API. | 1% of the eligible requests. |
| Freshness | 99% of the time the newest stored exchange rates are at most 12 hours old. | About 7 hours in 30 days. |

The SLOs are request-based (and evaluation-based for freshness), not time-based: ten minutes of errors at peak use weigh more than ten minutes during the night, because more requests fail. The numbers fit this system and are not copied from elsewhere: one user, one API replica (the in-memory rate limiter requires it), a database on the same node, and releases by rolling update without downtime. 99.5% leaves room for the occasional failed request during a restart of the database; the 0.5 s threshold is about ten times the usual duration of a request, and above the cost of the password hashing at login. An objective is a target to steer by, not a promise: meeting it does not mean that every request of every route was good, so the overview dashboard also shows the ratios by route.

### 5.1 Error budget policy

Decided in advance, so it is not argued during an incident:

| Budget left (30 days) | What happens |
|---|---|
| More than 25% | Normal work: features are released to `dev` and promoted to `staging` as usual. |
| 0–25% | Only fixes and reliability work are promoted to `staging`. The cause of the spending is written down in the issue of the alert. |
| Below 0 (missed) | Feature releases stop until the budget is positive again. If a release spent it, that release is reverted first ([README 7.4](../README.md#74-releases-promotion-and-rollback)). A short postmortem records the impact, the timeline, the contributing causes and an action with an owner and a checkable result. |

### 5.2 Burn rate alerts

The burn rate is the bad ratio divided by the allowed one: at 1 the budget lasts exactly 30 days. Following the multi-window method of the Google SRE Workbook, an alert needs both a long and a short window above the threshold, so a short spike does not page and the alert resolves soon after the problem is fixed:

| Alert | Long window | Short window | Burn rate | Budget used when it fires | Severity |
|---|---|---|---|---|---|
| `...FastBurn` | 1 h | 5 m | 14.4 | 2% in 1 hour | critical |
| `...SlowBurn` | 6 h | 30 m | 6 | 5% in 6 hours | warning |

With the traffic of one user, a single failed request out of three would be a 33% error ratio. A burn rate alert therefore also needs at least 10 eligible requests in its long window; below that the ratio says more about chance than about the service. This is a conscious trade-off: a total outage while nobody uses the application does not page through the SLO alerts, which is acceptable, because nobody is affected, and the scrape alerts still fire if the API itself is down.

## 6. Dashboards

The two dashboards are provisioned from `deploy/observability/grafana/dashboards` and cannot be saved from the UI: a change is a change of the JSON file in a pull request. `.github/scripts/check_observability.py` checks in CI that every recording rule they query exists and that their links point to existing sections of this document.

**PocketAdvisor - Service overview** (`/d/pocketadvisor-overview`, the home dashboard) is read from the top:

1. **Is there user impact?** Scrape status, traffic, 5xx ratio, share of slow requests, p95 latency, age of the exchange rates and the running version, all over the last 5 minutes. Read every ratio together with the traffic next to it.
2. **Rate, errors and duration by route (RED).** Narrows the problem down to routes and status codes. The *Route* variable filters this row; *All* means the API routes.
3. **Resources and saturation (USE).** CPU, memory, requests in flight, the thread pool queue, garbage collections and the decisions of the rate limiter: a direction for the cause, not the cause itself.
4. **Dependencies and the exchange rate worker.** The answers of Frankfurter and Resend, and the outcomes and age of the updates.
5. **Logs of the same time window.** The warnings and errors of the API, and the request log, from Loki.

The *API restart* annotation marks the moments the process started again (a deployment, a rollback or a crash); the *Version* panel tells which. A marker next to a spike is a reason to compare the versions, not a proof that the release caused it.

**PocketAdvisor - SLOs and error budgets** (`/d/pocketadvisor-slo`) shows, per SLO, the objective, the SLI over 30 days, the budget left, the burn rate in the windows of the alerts, and the alerts that are pending or firing.

*No data* on a panel is not a zero: either no sample reached Prometheus (check *Scrape*) or there was no eligible event in the window. The stat panels say which one they mean.

## 7. Alerts and runbooks

Every alert is owned by the maintainer of the repository (`owner: pocketadvisor-maintainer`). Critical alerts need attention within the hour while the application is in use, warnings within the next working day. The alerts are visible on the *Alerts* page of Prometheus (`http://localhost:9090/alerts`) and on the SLO dashboard. They are tested with synthetic series in `deploy/observability/prometheus/tests/pocketadvisor.test.yml`.

The first steps are the same for every alert, and all of them only read:

1. Write down the time window and what the alert says, before changing anything.
2. Open the overview dashboard on that window. Check the *Scrape* panel first: an alert about the data is not an alert about the service.
3. Separate facts from hypotheses. For every hypothesis, name a check whose result would differ if it were wrong, and run that check first.
4. Stabilize before explaining: if a release is the likely cause, reverting it is a valid first action even before the cause is understood. Recovery is then measured again with the same SLI, not declared from a green panel.

### PocketAdvisorApiAvailabilityFastBurn

**Meaning.** More than 7.2% of the API requests failed with 5xx, both in the last hour and in the last 5 minutes, with at least 10 requests in the hour. 2% of the 30-day error budget goes per hour.

**User impact.** Operations fail with "An unexpected error occurred."

**Check first.**
- *Responses by status code* and *5xx error ratio by route*: one route or all of them? One route points to a code path or a query, all of them to a shared dependency.
- The warnings and errors of the API in the logs panel or in Explore: `{service="api", level="Error"} | json`. The trace ID of an event leads to the request log of the same request.
- `/health`: if the database check fails, the readiness probe already takes the API out of the Service in Kubernetes. `docker compose ps` or `kubectl get pods` shows the state of the database.
- *Version* and the *API restart* annotation: did it start right after a release? Compare the same route before and after the version change.

**Competing hypotheses.** A new release broke a route (only the new version fails, one or a few routes) versus the database is unavailable or slow (every route that touches the database fails, `/health` is unhealthy, the database container restarted).

**Stabilize.** If a release is the likely cause, revert its release pull request (Argo CD) or `helm rollback` (section 6 of the README). If the database is down, bring it back; the API recovers without a restart.

**Recovered when** `pocketadvisor:sli_availability_errors:ratio_rate5m` is back below 0.5% with traffic, and the alert has resolved.

### PocketAdvisorApiAvailabilitySlowBurn

**Meaning.** More than 3% of the API requests failed with 5xx in the last 6 hours and in the last 30 minutes. 5% of the budget goes in 6 hours: not urgent, but the budget will not last the month.

**Check first.** The same as for the fast burn, on a 6-hour window: a route that fails now and then (a specific input, a race between two requests, a timeout to the database under load), rather than an outage. *5xx error ratio by route* usually shows it.

**Stabilize.** Usually a fix rather than a rollback. Record the cause in an issue and apply the error budget policy ([5.1](#51-error-budget-policy)).

**Recovered when** the 6-hour ratio is falling and the alert has resolved.

### PocketAdvisorApiLatencyFastBurn

**Meaning.** More than 14.4% of the API requests took longer than 0.5 s, in the last hour and in the last 5 minutes.

**User impact.** The application is slow; the requests still succeed.

**Check first.**
- *Latency of the selected routes* by route: is one route slow or every route?
- *Saturation*: a growing thread pool queue or many requests in flight with a moderate CPU means waiting (for the database, a lock, a dependency), not computing.
- *CPU* and *Memory* against the limits of the container (512 MiB in the Helm chart): a process near its memory limit spends its time in garbage collection (*Garbage collections*, gen2).
- *Calls to dependencies*: only the worker and the email sending call outside, so a slow Resend API slows down registration and password reset only.

**Competing hypotheses.** A slow query after a change (one route, new version only) versus a resource limit of the node or the database (every route, both versions, CPU or memory near the limit). Compare the same route before and after the version change, with similar traffic.

**Stabilize.** Revert the release if only the new version is slow; otherwise remove the resource limit that is hit (the resources in the Helm values, in a pull request).

**Recovered when** `pocketadvisor:sli_latency_slow:ratio_rate5m` is back below 1% with traffic.

### PocketAdvisorApiLatencySlowBurn

**Meaning.** More than 6% of the API requests took longer than 0.5 s in the last 6 hours and in the last 30 minutes.

**Check first.** The p95 and p99 of each route over days: a route that grows slower with the amount of data (the transactions of an account, the item history) is a missing index or a query that loads too much. The latency of that route against the number of rows it reads tells.

**Stabilize.** A fix (index, query, paging) in a pull request; apply the error budget policy.

### PocketAdvisorExchangeRatesStale

**Meaning.** The worker has not stored the exchange rates successfully for more than 12 hours (two refresh intervals). The API stays healthy, but the transfers between currencies use old rates.

**Check first.**
- *Exchange rate updates*: are there failures, or no updates at all? Failures mean the worker runs but cannot finish; no updates mean the worker does not run.
- The worker's own log events: `{service="api"} | json | Category="PocketAdvisor.WebApplication.Workers.ExchangeRateWorker"`. *The exchange rate update failed* names the reason.
- *Calls to dependencies* for `api.frankfurter.dev`: no calls, errors (`error_type`) or 5xx?

**Competing hypotheses.** The Frankfurter API is unreachable or failing (calls with errors or 5xx, the same from another machine) versus the database rejects the insert (calls succeed, the worker logs a database error).

**Stabilize.** Nothing has to be done in a hurry: the worker retries every 6 hours, and the API uses the newest stored rate. If the source is down for days, `ExchangeRates:ApiUrl` can point to another compatible source (a configuration change, in a pull request).

**Recovered when** `pocketadvisor:exchange_rates:age_seconds` drops below 6 hours.

### PocketAdvisorExchangeRatesNeverUpdated

**Meaning.** The API has been scraped for 30 minutes after its start, but it has not reported a single successful update. The worker updates right after the start, so this is not a slow source but a failing one.

**Check first.** The same as for *PocketAdvisorExchangeRatesStale*. Right after a fresh setup, the most common cause is that the container cannot reach the internet (no outbound HTTPS from the Compose network or the cluster).

**Recovered when** `pocketadvisor_exchange_rate_last_success_timestamp_seconds` has a value.

### PocketAdvisorApiScrapeFailing

**Meaning.** Prometheus could not scrape `api:9464` for 2 minutes. Meanwhile the SLIs have no data, so no SLO alert can fire: this alert stands for all of them.

**Check first.**
- The *Targets* page of Prometheus (`http://localhost:9090/targets`): the error tells a refused connection (the API is down or restarting), a timeout (the API is overloaded) and a bad answer (the exporter) apart.
- From the host: `curl -i http://localhost:5078/health` (the API itself) and `curl -s http://localhost:9464/metrics | head` (the metrics port). If the API answers and the metrics do not, the observation path is broken, not the service.
- `docker compose ps api` and its logs: a crash loop shows as restarts.

**Recovered when** `up{job="pocketadvisor-api"}` is 1 and the SLIs have values again.

### PocketAdvisorApiTargetMissing

**Meaning.** The `pocketadvisor-api` job has no target at all: not a failing scrape, but no scrape. This happens when the scrape configuration changed or was not loaded.

**Check first.** `promtool check config` on `deploy/observability/prometheus/prometheus.yml` (README 8.4), and the *Configuration* page of Prometheus: does it show the `pocketadvisor-api` job?

**Recovered when** `up{job="pocketadvisor-api"}` exists and is 1.

## 8. Evidence

Each claim of this document has a check that would fail if it were false:

| Claim | Evidence |
|---|---|
| The request log has the route template, the final status code and the trace ID, and never the path, its identifiers or the query string; health checks only at Debug. | `RequestLoggingMiddlewareTests` (unit tests). |
| The worker metrics report both outcomes from the start, and the time of the last success only after one. | `ExchangeRateMetricsTests` (unit tests). |
| The metrics port is configured and validated at start-up. | `ConfigurationExtensionsTests` (unit tests). |
| The running image exports the requests by route template and status code, with no identifier in a label; the worker reports its updates; `/metrics` is only on the metrics port, and the API is not on it. | `MetricsTests` (integration tests, on the built image). |
| The SLI rules treat a missing 5xx series, no traffic and a counter reset correctly, and every alert fires exactly in its situation (including too little traffic to page). | `promtool test rules` in the `observability-config` CI job. |
| The configuration of Prometheus, Loki and Alloy is valid for the versions that run it. | `promtool check config`, `loki -verify-config`, `alloy fmt` in the same job. |
| The dashboards only query recording rules that exist, and every runbook link has a section. | `check_observability.py` in the same job, with its own unit tests in `gate-tests`. |
| The whole data path works on the image under test: Prometheus scrapes it, every rule evaluates, the SLIs have values, Loki has the request log, Grafana provisioned both dashboards. | The *Check the telemetry of the test run* step of the `integration-tests` CI job. |

## 9. Investigating with an AI assistant

An AI assistant only sees what it is given or what it checks with a tool, so its explanation stays a hypothesis until the system's own data supports it. When one helps with an incident:

- Give it the measurement contract (section 3), the time window, what changed, and the measured values, without secrets and personal data. A short, exact extract helps more than a long log dump.
- Ask it to separate facts from assumptions, to give two competing hypotheses, and a read-only check for each, with the result that would strengthen or weaken it. Ask it not to change any configuration or state yet.
- Before applying a fix it proposes: which observation justifies it, what result is expected, how a wrong assumption would show, and that the same SLI is measured again afterwards.
- PromQL written with an assistant goes into `rules/pocketadvisor.rules.yml` only together with a case in `tests/pocketadvisor.test.yml` that covers it, including a counter reset and a missing series. This is how the rules of this repository were written: the tests caught what a familiar-looking expression would have hidden, such as the missing 5xx series that made the error ratio disappear instead of being 0.

The final record of an incident has four parts, whoever helped: what was observed, what was concluded, what was changed, and what proved the result.

## 10. Limits

- **The stack runs on the developer machine (Docker Compose).** The Kubernetes environments of the README declare the metrics port, but no Prometheus runs in the Kind cluster, so they are not observed. The 30-day SLO only covers the time the stack was running.
- **No notification path.** There is no Alertmanager, so an alert is seen on the *Alerts* page and the SLO dashboard, not delivered. A delivered alert would need a receiver and a test of the delivery, which is a separate task from the rules.
- **No trace backend.** The trace ID connects the log events of a request, but the time of the parts of a request (database, dependency) is only visible in aggregate, in the metrics.
- **Measured inside the API.** The latency does not include the network, nginx and the browser; a problem before the API (DNS, CORS, a broken frontend) does not show in the SLIs. A synthetic probe from outside would cover it.
- **Single Prometheus, single Loki, no backups.** Losing their volumes loses the history, including the SLO window.
- **The Docker socket.** Alloy needs the Docker API to read the container logs. The socket is mounted read-only, but that only protects the file: whoever uses the API controls the host. This is acceptable on a developer machine and a CI runner, not on a shared host.
