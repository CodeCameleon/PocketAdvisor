# Metrics, Structured Logging, Dashboards and SLIs/SLOs

**Date:** 2026-12-13

---

## Turn 1

### User Prompt

> I want you to do the 8. point of the grading now. The course note are in your context.

### Assistant Thinking

Grading point 8 is "Metrics, logging, dashboards, and SLIs/SLOs" (7 points). Read the course notes of practice 11 (*Observability, SRE és incident-diagnózis*) from the project files: measurement contract, metric types, labels and cardinality, RED/USE, rate-then-sum, error ratio with the same population in numerator and denominator, histogram p95, dashboards with a reading order, "no data" vs zero, structured logs and correlation, SLI/SLO/error budget, multi-window burn rate alerts, runbooks, testing AI-written PromQL with `promtool test rules` on synthetic series.

Explored the repository: ASP.NET Core (.NET 11) API with health checks, an exchange rate `BackgroundService`, `LoggerMessage`-based logging but no metrics; Docker Compose, a Helm chart with Kind and Argo CD, and a large CI pipeline that runs restores in locked mode with warnings as errors.

Environment limits: no .NET SDK, NuGet and Docker Hub blocked, so nothing could be built or run. Checked package versions on nuget.org via web search (OpenTelemetry 1.21.0, Prometheus exporter 1.21.0-beta.1) and image tags with `git ls-remote` (Prometheus v3.17.0, Grafana 13.3.3, Loki 3.7.11, Alloy v1.22.1). Downloading the Prometheus release to run `promtool` locally was refused by an automatic safety check.

Design decisions:
- OpenTelemetry with the built-in meters of ASP.NET Core, Kestrel, rate limiting, `HttpClient` and the .NET runtime, plus an own meter for the exchange rate worker (`updates_total{outcome}` pre-created with 0, `last_success_timestamp_seconds`).
- Metrics on a separate port (9464), selected by `Connection.LocalPort` (not the spoofable `Host` header), 404 for everything else; scrape requests excluded from the HTTP metrics via `IHttpMetricsTagsFeature.MetricsDisabled`.
- JSON console logging with scopes; a `RequestLoggingMiddleware` logging route template (never path or query), status, duration and W3C trace ID; health checks at Debug.
- Prometheus, Loki, Alloy and Grafana as an optional `observability` Compose profile; dashboards and data sources provisioned read-only; no admin user.
- Recording rules for availability, latency and exchange-rate freshness SLIs; ratios have no value without traffic; a missing 5xx series is 0 only with traffic; multi-window burn rate alerts (14.4 / 6) with a minimum of 10 requests; scrape and freshness alerts; runbooks.
- Evidence: unit tests, integration tests on the built image, `promtool test rules` (11 cases), config validation, a dashboard/rule/runbook consistency script, and an end-to-end telemetry check in the integration test CI job.

### Assistant Response

Point 8 (metrics, logging, dashboards and SLIs/SLOs) is in the repo, but it could not be built, tested or run in this session: no .NET SDK, Docker Hub blocked, and an automatic safety check refused the Prometheus download for running `promtool` locally. The C# code, the alert-rule tests and the Grafana/Loki/Alloy setup have not run yet; CI will be the first real check. Only the new Python consistency check and its tests were run, and they pass. Nothing is committed, and the branch is `dev`.

The IDE restored the packages in the background, so the new OpenTelemetry versions are already in the three `packages.lock.json` files; commit them with the rest (CI restores in locked mode).

**What's in place**
- **Metrics:** OpenTelemetry, served only on `9464/metrics`. The API port returns 404 for `/metrics`, the metrics port 404 for everything else. Requests are labelled by route template, never by path.
- **Exchange rate worker:** reports how each update ended and when the last success happened.
- **Logs:** JSON, one line per event; one event per request with route template, status code, duration and trace ID; no paths, IDs or query strings.
- **Monitoring stack:** Prometheus, Loki, Alloy and Grafana as the optional `observability` profile of `docker-compose.yml`, configured from `deploy/observability`.
- **SLOs (30-day rolling):**

  | SLO | Target |
  |---|---|
  | Availability | 99.5% of API requests are not 5xx |
  | Latency | 99% of API requests take ≤ 0.5 s |
  | Exchange rate freshness | 99% of the time the rates are ≤ 12 h old |

- **Alerts:** 8 alerts, each with a runbook; the error-rate alerts require at least 10 requests in the long window.
- **Dashboards:** a service overview (user impact → per route → resources → dependencies → logs) and an SLO dashboard with error budgets.
- **Documentation:** `Documentation/OBSERVABILITY.md` (measurement contract, error budget policy, runbooks) and a new README section 8.

**How it's checked:** unit tests (request logging, worker metrics), integration tests (`MetricsTests` on the built image, including no ID in a label), a new `observability-config` CI job (`promtool test rules` on 11 synthetic scenarios, Loki/Alloy config validation, dashboard consistency script), and an end-to-end telemetry check in the integration-tests job.

**What you need to run**
1. `dotnet build` and `dotnet test` in `Backend`.
2. The `promtool test rules` command in README 8.4.
3. `docker compose --profile observability up -d --build --wait`, then http://localhost:3000.

**Limits:** the Kind environments aren't monitored; no Alertmanager; Alloy needs the Docker socket (fine on a dev machine or CI runner only); the Prometheus exporter is a prerelease (`1.21.0-beta.1`).

**Separate from this task:** `DOCUMENTATION.md` had outdated versions (C# 13, JwtBearer 10, SDK pinned to .NET 10).

---

## Turn 2

### User Prompt

> You forgot to create a new branch

### Assistant Response

Created `feature/observability` from `dev` and switched to it; the uncommitted changes came along, nothing is committed. A leftover `.git/objects/maintenance.lock` predates the session; delete it if git reports a maintenance run already going.

---

## Turn 3

### User Prompt

> Please move the TelemetryNames to the Constants folder

### Assistant Response

`TelemetryNames` is now in `Constants/TelemetryNames.cs`, namespace `PocketAdvisor.WebApplication.Constants`.

- **Imports:** `ExchangeRateMetrics.cs` and `TelemetryExtensions.cs` now import the new namespace.
- **Style:** `#region` blocks dropped to match `CookieNames` and the other constants.
- **Not built:** the next `dotnet build` confirms it.

---

## Turn 4

### User Prompt

> Avoid potentially expensive logging:105 and 106
> RequestLoggingMiddleware
>
> Please fix this.

### Assistant Response

Wrapped the `LogRequestCompleted` call in `if (Logger.IsEnabled(level))`, with the duration computed inside the block, so `Math.Round(...)` and `GetTraceId(context)` only run when the event is written. The route is still looked up first, because it decides the level.

---

## Turn 5

### User Prompt

> Nope, it is still there

### Assistant Thinking

The analyzer (CA1873) apparently does not match an `IsEnabled` guard to a log level passed as a parameter, and flags any method call in the arguments of the logging call. Moving the computations into locals removes the flagged expressions.

### Assistant Response

The log call no longer computes anything itself:

```csharp
if (!Logger.IsEnabled(level))
{
    return;
}

string method = context.Request.Method;
int statusCode = context.Response.StatusCode;
double durationMs = Math.Round(Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds, 1);
string traceId = GetTraceId(context);

LogRequestCompleted(Logger, level, method, route, statusCode, durationMs, traceId);
```

Output and unit tests are unaffected; please rebuild to confirm the warning is gone.

---

## Turn 6

### User Prompt

> Move the CapturedLogEvent into a separate file.

### Assistant Response

`CapturedLogEvent` now has its own file, `Fakes/CapturedLogEvent.cs`, with its doc comment; `CapturingLogger.cs` holds only the logger. Both stay in `PocketAdvisor.UnitTests.Fakes`.

---

## Turn 7

### User Prompt

> The RecordedMeasurement is not needed

### Assistant Response

Removed `RecordedMeasurement`; the recorder stores `List<(string Instrument, long Value, string? Outcome)>`. Added a helper for the expected values:

```csharp
private static (string Instrument, long Value, string? Outcome) Measurement(string instrument, long value,
    string? outcome = null)
{
    return (instrument, value, outcome);
}
```

A literal `1` would otherwise make an `int` tuple that NUnit could treat as unequal to the recorded `long`, and a bare `null` in a tuple literal has no type. The collection expressions with an untyped `new(...)` were changed back to `new[] { ... }`, because they would no longer compile.

---

## Turn 8

### User Prompt

> Please update the documentation found mistakes.

### Assistant Response

Corrected nine outdated statements in `Documentation/DOCUMENTATION.md`:

| Statement | Was | Now | Checked against |
|---|---|---|---|
| Backend language | C# 13 | C# 15 | .NET 11 SDK, `LangVersion latest` |
| JWT authentication package | JwtBearer 10 | JwtBearer 11 | `Directory.Packages.props` (11.0.0) |
| SDK pinned by `global.json` | .NET 10 line | .NET 11 line | `global.json` (11.0.100) |
| Angular (two places) | 21 | 22 | `package.json` (22.3.x) |
| Angular Material | 21 | 22 | `package.json` (22.3.2) |
| TypeScript | 5.9 | 6.0 | `package.json` (6.0.3) |
| angular-eslint | v21 line | v22 line | `package.json` (22.8.0) |
| Dependabot schedule | daily | weekly, Monday mornings | `.github/dependabot.yml` |

C# 15 is the only one not read directly from a file. `README.md` and `OBSERVABILITY.md` had none of these mistakes.

---

## Turn 9

### User Prompt

> Export

### Assistant Response

Exported to `Prompts/observability-and-slos.md`.
