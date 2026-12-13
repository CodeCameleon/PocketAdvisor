# PocketAdvisor — Project Documentation

## Table of Contents

1. [Project Overview](#1-project-overview)
2. [Technology Stack](#2-technology-stack)
   - 2.1 [Backend](#21-backend)
   - 2.2 [Frontend](#22-frontend)
   - 2.3 [Infrastructure](#23-infrastructure)
3. [Architecture](#3-architecture)
   - 3.1 [Backend Architecture](#31-backend-architecture)
   - 3.2 [Frontend Architecture](#32-frontend-architecture)
4. [Data Model](#4-data-model)
5. [API Reference](#5-api-reference)
6. [Authentication & Security](#6-authentication--security)
7. [Functional Requirements](#7-functional-requirements)
8. [Non-Functional Requirements](#8-non-functional-requirements)

---

## 1. Project Overview

PocketAdvisor is a personal finance management web application that allows users to track their income, expenses, and transfers across multiple accounts. Users can categorize transactions, attach trackable items with physical quantities to each transaction, and inspect spending history on a per-item basis through interactive charts.

The application supports two user roles:

- **User** — the standard account holder who manages their own accounts, categories, items, and transactions.
- **Administrator** — a privileged operator who can create, rename, and delete global categories available to all users.

---

## 2. Technology Stack

### 2.1 Backend

| Concern | Choice | Reasoning |
|---|---|---|
| Runtime | **.NET 11 (ASP.NET Core)** | .NET's mature async model, first-class dependency injection, and strongly-typed configuration make it well-suited for building REST APIs. .NET 11 is the latest release. |
| Language | **C# 15** | Strongly typed, with modern features (records, required members, pattern matching) that improve clarity and reduce bugs. |
| ORM | **Entity Framework Core 11 (EF Core)** | Code-first migrations, LINQ-based queries, and change tracking remove the need to write raw SQL for standard CRUD, while still allowing raw queries when needed. |
| Database provider | **Npgsql for EF Core** | The official, well-maintained PostgreSQL driver for EF Core; chosen because the database is PostgreSQL. |
| Validation | **FluentValidation 12** | Declarative, chainable validators that live in dedicated classes, keeping controllers and services clean. Integrates seamlessly with ASP.NET Core's dependency injection and `ValidationProblemDetails` error format. |
| Result handling | **FluentResults 4** | A functional-style `Result<T>` / `Result` wrapper that avoids exception-driven control flow for expected business errors (not-found, conflict, invalid input). Errors carry structured metadata so controllers can map them to the correct HTTP status code without conditional logic scattered across the codebase. |
| Authentication | **Microsoft JWT Bearer (JwtBearer 11)** | Standard bearer-token authentication baked into ASP.NET Core; avoids third-party auth servers for a university-scale project while still being industry-standard. |
| Rate limiting | **ASP.NET Core rate limiting middleware** | Part of the shared framework, so no third-party dependency is needed. The sliding-window algorithm was chosen over a fixed window because a fixed window allows a double burst around the period boundary. |
| Password hashing | **ASP.NET Core Identity `PasswordHasher<T>`** | Provides PBKDF2-based hashing with a built-in rehash path (`SuccessRehashNeeded`), so password security can be upgraded transparently without breaking existing sessions. |
| Email delivery | **Resend SDK** | Resend offers template-based transactional email with a minimal SDK. Templates for email-verification and password-reset are maintained in the Resend dashboard and referenced by GUID, keeping HTML out of source control. |
| Exchange rates | **Frankfurter API (version 1) + hosted `BackgroundService`** | Frankfurter is a free, open-source API over the daily reference rates of the European Central Bank: it needs no API key, and the ECB rates come from a single official source, so cross rates derived from them stay consistent. Version 1 is used because it serves the ECB data only. It is deprecated in favour of version 2 but remains available, and the base URL is configurable. A hosted `BackgroundService` inside the API process was chosen over a separate worker container: it needs no extra image, build, scan or deployment, which suits a single-user system, and it reuses the existing services, repositories and transaction manager. |
| Secrets management | **SecureStore** | Sensitive configuration values (JWT signing key, token HMAC secrets, Resend API key) are stored in an encrypted `secrets.bin` file rather than plain `appsettings.json` or environment variables, reducing accidental exposure. |
| Metrics | **OpenTelemetry .NET + Prometheus exporter** | ASP.NET Core, Kestrel, `HttpClient` and the .NET runtime already measure themselves through `System.Diagnostics.Metrics` (request duration by route template, connections, outgoing calls, CPU, memory, GC, thread pool), so the API only adds what is its own: the outcome and the time of the last success of the exchange rate worker. OpenTelemetry collects these meters and serves them in the Prometheus text format on a separate port that the users never reach. OpenTelemetry was chosen over a Prometheus-specific client library because it is the vendor-neutral standard that the built-in meters are designed for, so the same instrumentation could be exported over OTLP later without code changes. The Prometheus exporter is still a pre-release package; it is pinned like every other package and updated by Dependabot. |
| Logging | **`Microsoft.Extensions.Logging` with the JSON console formatter** | The logs go to standard output, as a container should write them, one JSON object per line with the logging scopes, so a collector can parse them without guessing and every event of a request carries its W3C trace ID. `RequestLoggingMiddleware` writes one event per request with the route template, never the path or the query string, so identifiers and tokens do not reach the logs. All log messages use source-generated `LoggerMessage` methods. |
| API documentation | **Swashbuckle / Swagger** | Auto-generates an OpenAPI spec from controller attributes, giving developers a browsable, testable API surface with zero extra effort. |
| Static analysis | **.NET analyzers + `.editorconfig` + `dotnet format`** | The built-in .NET analyzers run on every build with the recommended rule set of the latest analysis level, and `EnforceCodeStyleInBuild` makes the compiler enforce the C# code style and naming rules of the root `.editorconfig` too, so the IDE, `dotnet build` and `dotnet format --verify-no-changes` report the same findings. Every warning is treated as an error, locally as well as in CI, so a build with any finding fails. No third-party analyzer package is needed. |
| Reproducible builds | **`global.json` + `nuget.config` + NuGet lock files** | `Backend/global.json` pins the SDK to the .NET 11 line, and every project commits a `packages.lock.json` with the exact direct and transitive package versions and their hashes. `Backend/nuget.config` clears the machine-level package sources and maps every package to nuget.org, so local and CI restores use the same single source. On GitHub Actions the restore runs in locked mode, so a changed dependency graph fails the build instead of slipping in silently. NuGet audit checks all packages, transitive ones included, for known vulnerabilities. |

### 2.2 Frontend

| Concern | Choice | Reasoning |
|---|---|---|
| Framework | **Angular 22** | A full-featured, opinionated framework that provides routing, forms, HTTP client, dependency injection, and a component model out of the box — reducing the number of individual library decisions. Its module and lazy-loading system directly maps to PocketAdvisor's feature areas (accounts, categories, items, admin). |
| Language | **TypeScript 6.0** | Catches type errors at compile time, making it easier to keep frontend models in sync with backend DTOs. |
| UI component library | **Angular Material 22** | Google's officially supported Material Design component library for Angular. Provides accessible, polished components (dialogs, tables, form fields, buttons, icons) that accelerate development and enforce visual consistency. Chosen because it integrates natively with Angular's change detection, animations, and CDK. |
| HTTP client | **Angular `HttpClient` with Fetch API** | The native Angular HTTP client, configured with `withFetch()` to use the modern browser Fetch API instead of `XMLHttpRequest`, giving better streaming and abort support. |
| Reactive state | **Angular Signals** | Used for component-level state (`signal()`, `computed()`) to avoid unnecessary re-renders and make reactivity explicit without introducing a third-party state library. |
| Session persistence | **In-memory JWT + `HttpOnly` refresh token cookie** | The JWT is held only in a signal in memory, and the refresh token is set by the backend as an `HttpOnly; Secure; SameSite=Strict` cookie, so neither token can be read from any storage by an injected script. Sessions survive page reloads because an app initializer exchanges the cookie for a new JWT on startup. |
| Charts | **Chart.js (CDN)** | A lightweight, canvas-based charting library loaded via a CDN `<script>` tag in `index.html`. Avoids bundling Chart.js into the main chunk — reducing initial download size — while still being available globally. Because no Chart.js package (and therefore no type definitions) is installed, `item-detail.ts` declares minimal local types for the parts of the library it uses. |
| Configuration | **Runtime `config.js`** | The API base URL is not compiled into the bundle. `index.html` loads `/config.js` before the application, and the web container writes that file (and the matching `connect-src` of the Content-Security-Policy) from its `API_URL` environment variable when it starts. So the image CI builds, scans and tests is the same one that runs in every environment, and only its configuration differs. The development server serves `src/runtime-config/config.js`, which targets the local backend. The production build has no fallback URL: without `config.js` it fails at startup instead of calling a wrong backend. |
| Code formatting | **Prettier** | Enforces a consistent code style across all TypeScript, HTML, and CSS files with no per-developer configuration drift. `prettier --check` verifies the formatting without changing files; build output and dependencies are excluded in `.prettierignore`. |
| Linting | **ESLint + typescript-eslint + angular-eslint** | `ng lint` runs ESLint with the recommended rule sets of ESLint, typescript-eslint and angular-eslint (`eslint.config.mjs`), including the template and accessibility rules for the HTML templates, so unused code, `any` types and Angular-specific mistakes are reported before review. angular-eslint follows the Angular major version, so it is kept on the v22 line together with the framework. |
| Dependency management | **`package-lock.json` + `npm ci` + `npm audit`** | The lock file pins every direct and transitive package with its integrity hash, and `npm ci` installs exactly those versions, in the Docker build as well as in the static checks. `npm audit --omit=dev --audit-level=high` fails on any known high or critical vulnerability in the production dependencies, the code shipped to the browser. Development tooling is outside this gate. Chart.js is loaded from a CDN, so it is not covered by the audit. |

### 2.3 Infrastructure

| Concern | Choice | Reasoning |
|---|---|---|
| Database | **PostgreSQL 19 (Alpine)** | A robust, open-source relational database. The Alpine image keeps the container footprint small. PostgreSQL's support for `uuid` primary keys, precise `numeric` types, and JSON fits the data model well. |
| Web server | **nginx (unprivileged image)** | Serves the built Angular bundle in the frontend container. It is small, fast at serving static files, and the `nginx/nginx-unprivileged` image runs as a non-root user out of the box. The slim Alpine variant of the stable line is used: it is rebuilt weekly on the current Alpine release and leaves out the dynamic modules and `curl`, which this configuration does not need, so the image has fewer packages to scan and patch. The older `nginxinc/nginx-unprivileged` images are no longer updated since NGINX 1.30.6. The configuration adds the SPA fallback to `index.html`, caching rules for the hashed bundle files, gzip compression, and the security headers. |
| Containerisation | **Docker Compose** | A single `docker-compose.yml` runs the database, the backend API and the frontend. Settings come from a git-ignored `.env` file (template: `.env.example`), and the database keeps its data in a named volume. The API image is built by a multi-stage `Backend/Dockerfile`: the .NET SDK is only used in the build stage, and the runtime image runs as a non-root user and contains no secrets. The API only starts once the database health check passes, and its own `GET /health` check lets Compose wait for a usable service. The frontend image is built by a multi-stage `Frontend/Dockerfile`: Node.js only exists in the build stage, and the runtime image is an unprivileged nginx serving the static bundle with its own `GET /health` check. All ports are published on the loopback interface only. |
| Orchestration | **Kubernetes (Kind) + Helm** | `deploy/charts/pocketadvisor` packages the API and web Deployments, the PostgreSQL StatefulSet with its persistent volume, the Services, a NetworkPolicy that only lets the API reach the database, and a `helm test` smoke test. Every environment (`deploy/environments/<name>/values.yaml`) is a separate release in its own namespace, with its own Secrets, database and configuration, and pins the version it runs, so switching the version is a reviewed one-line change and `helm rollback` returns to an earlier revision. `values.schema.json` rejects invalid values before anything is rendered. The containers run as non-root users with a read-only root file system, no Linux capabilities and the default seccomp profile, and the API has separate liveness (`/health/live`) and readiness (`/health`) probes. Kind (`deploy/kind/cluster.yaml`, node image pinned by digest) runs the cluster locally and in CI on one node, which shows the deployment model but not node-failure tolerance. Secrets never appear in a values file: on the cluster Argo CD manages they are inputs of the OpenTofu platform stack, on the throwaway clusters of CI they are created by `deploy/scripts/create-secrets.sh`. |
| Continuous delivery | **Argo CD (GitOps)** | Argo CD runs in the Kind cluster and keeps the `dev` and `staging` environments in the state that `main` describes: the chart rendered with each environment's values file. It is installed by OpenTofu from one pinned release whose manifest is checked against its SHA-256 (`deploy/opentofu/platform/argocd.tf`), and a root Application reconciles the project and the Applications themselves from `deploy/argocd/apps`, so the delivery setup is reviewed like code. Sync is automated with self-heal and prune: a merged change is applied without a manual step, and a change made on the cluster by hand is reverted. The project only allows this repository, the two namespaces and the kinds the chart renders, not Secrets, which are created out of band. The chart's smoke test runs as a PostSync hook, so a sync only succeeds once the API and the frontend answer through their Services. Releases are pull requests: `.github/workflows/release.yml` proposes the digests that CI published for dev after verifying their signed build provenance, and promotes the exact digests dev runs to staging; merging is the approval, and reverting the commit is the rollback. Pull-based delivery was chosen over a deployment step in CI because the cluster runs on a developer machine that GitHub cannot reach, CI never needs credentials for the cluster, and drift is visible and corrected continuously instead of only at the next deployment. |
| Infrastructure as code | **OpenTofu** | Two stacks under `deploy/opentofu` declare the platform the environments run on: the cluster stack creates the Kind cluster from `deploy/kind/cluster.yaml` (the same file CI's throwaway clusters use, and a field the stack does not translate fails the plan), and the platform stack installs the pinned Argo CD release, creates the namespace and the two Secrets of each environment and applies the root Application, which hands everything above to Argo CD. Each object has one owner: OpenTofu the platform, Argo CD what Git describes, and CI checks that a plan after Argo CD's syncs finds no change. Two stacks with separate states, because the Kubernetes providers need a running cluster already at plan time and a change of Argo CD should not be able to plan a replacement of the cluster. The state is local (one user, one machine, no second writer to coordinate), and the state and every saved plan are encrypted with a passphrase, because they hold the cluster's admin key and the application secrets. The provider releases are pinned by the committed lock files, destroying the cluster or a namespace (and with it a database) is blocked by `prevent_destroy`, and the platform stack checks the nodes behind its kubectl context before it plans. A local Kind cluster was chosen over a cloud account because the system serves one user: a cloud would add costs and credentials without changing what the configuration shows, and only the cluster stack would change for a managed cluster. CI applies both stacks from scratch on every run, checks that a second plan is empty, and checks that a Secret deleted by hand is found as drift and restored. |
| Dockerfile linting | **hadolint** | `hadolint` checks both Dockerfiles against the Dockerfile best-practice rules and runs ShellCheck on the shell commands in the `RUN` steps. The shared `.hadolint.yaml` at the repository root makes every finding fail the check, only allows base images from `mcr.microsoft.com` and Docker Hub, and requires the OCI title, version and source labels on every final image. The tool runs from a `hadolint/hadolint` image pinned by tag and digest, so the rules do not change without a deliberate version bump. The API runtime image installs no extra OS packages, it only upgrades the packages of the base image (`apt-get upgrade`, like `apk upgrade` in the frontend image): its health check uses the built-in `/dev/tcp` of bash, not `curl`, so the image stays smaller and has one less package to scan and patch. |
| Continuous integration | **GitHub Actions** | `.github/workflows/ci.yml` runs on every pull request to and every push to `main` (the release branch) and `dev` (the working branch). The backend and frontend static checks, the backend and frontend unit tests, the Dockerfile lint, a secret scan and the unit tests of the security gate run in parallel; the images are built only once all of them pass. The built images are then scanned, the built API image is started with its database, smoke tested, and integration tested over HTTP, and both images are deployed with the Helm chart into two environments of a Kind cluster, where a version switch, a rollback and the replacement of the database and API pods are tested. The chart itself is linted, validated against the Kubernetes API schemas and scanned for misconfigurations together with the other static checks. Each image is built once and saved as an archive with a SHA-256 checksum and a `build-info.json`, so the later jobs check exactly the built artifact instead of a rebuild. Every job has read-only access, no job uses secrets, and every action is pinned to a full commit SHA. GitHub Actions was chosen because the repository is hosted on GitHub, so the results appear directly on the commits and pull requests. |
| Integration testing | **NUnit against the built image + PostgreSQL** | The integration tests call the API over HTTP as it is delivered: the image the CI pipeline built, started through `docker-compose.yml` with its PostgreSQL database. A real database instead of an in-memory provider is the point: the migrations, the unique indexes, the delete behaviours and the SQL translation of the queries only show their real behaviour on PostgreSQL. A Compose override changes only settings, never the image: a throwaway SecureStore, a raised rate limit (every test request comes from one address), and an optional `Resend:ApiUrl` that sends the emails to a small recording stub, so registration, verification and password reset are tested end to end without a Resend key. An `ExchangeRates:ApiUrl` setting does the same for the background worker: it fetches fixed euro rates from a second stub instead of the Frankfurter API, so the run does not depend on the network and the stored rates are known in advance. A smoke test runs first, so a broken image fails fast. |
| Image scanning | **Trivy + security gate** | Trivy (pinned version, installed only after its SHA-256 is verified) produces a CycloneDX SBOM and a vulnerability report of each built image archive. A separate gate script (`.github/scripts/security_gate.py`) applies `.github/security-policy.json` and returns PASS, BLOCK or ERROR: CRITICAL and HIGH findings block, an incomplete report, a report about another image or a vulnerability database older than 24 hours is an ERROR, and an accepted finding needs a narrow, owned exception with an expiry. Keeping the scanner and the decision separate keeps the policy readable, reviewable and testable on its own, the gate has its own unit tests. The reports and the decision are kept as a run artifact. The same Trivy release also scans the source for committed secrets, in the files and in every file version of the Git history. A scheduled workflow (`security-rescan.yml`) repeats the scan and the gate every day for the exact digests that `dev` and `staging` run, after verifying their provenance, because a verdict made at build time does not cover advisories published later. On `main`, the `publish` job pushes the exact scanned archive to GitHub Container Registry by digest and attaches a signed build provenance and the SBOM to that digest (`actions/attest-*`, keyless, using the run's OIDC identity), so the origin and the inventory of a published image can be verified with `gh attestation verify`. The expected image ID and archive checksum are passed between jobs as job outputs, not only inside the artifact, so replacing the artifact is detected. |
| Observability | **Prometheus + Grafana + Loki + Grafana Alloy (Docker Compose profile)** | The `observability` profile of `docker-compose.yml` runs the stack next to the application, configured entirely from `deploy/observability`. Prometheus scrapes the metrics port of the API, keeps 35 days of data and evaluates the recording rules that compute the SLIs once (availability, latency and the freshness of the exchange rates) and the multi-window burn rate alerts on them. Alloy reads the container logs through the Docker API and ships them to Loki, with only low-cardinality labels (service, level) and the trace ID as structured metadata. Grafana shows two provisioned, read-only dashboards: a service overview with a fixed reading order (user impact, RED by route, USE of the process, dependencies, logs) and the SLOs with their error budgets. The rules are tested with `promtool test rules` on synthetic series in CI, and the whole data path is checked on the image under test. A Compose profile was chosen over an in-cluster stack because the SLOs of a single-user system are measured where it runs, and the stack stays optional for everyone else. The measurement contract, the SLOs, the error budget policy and the runbooks are in `Documentation/OBSERVABILITY.md`. |
| Dependency updates | **Dependabot** | `.github/dependabot.yml` checks weekly (Monday mornings) and opens pull requests against `dev` for the pinned action SHAs, the NuGet and npm packages and the base images, so pinning does not turn into silently outdated dependencies. Every update goes through the full pipeline. |

---

## 3. Architecture

### 3.1 Backend Architecture

The backend follows a layered architecture organized into six separate C# projects within a single solution (`PocketAdvisor.sln`). Each project has a clear responsibility and depends only on the layers below it.

```
PocketAdvisor.WebApplication       ← HTTP entry point (controllers, middleware, DI wiring)
         │
         ▼
PocketAdvisor.Services             ← Business logic, validation, JWT generation, token management, email dispatch
         │
         ▼
PocketAdvisor.Repositories         ← Data access abstraction (generic CRUD over EF Core)
         │
         ▼
PocketAdvisor.DbContexts           ← EF Core DbContext, migrations, TransactionManager, DataSeeder
         │
         ▼
PocketAdvisor.Entities             ← Domain entity classes and value objects (e.g. Quantity)
         │
         ▼
PocketAdvisor.Enums                ← Shared enumerations (roles, token types, currencies, units)
PocketAdvisor.Requests             ← Inbound DTO records validated by FluentValidation
PocketAdvisor.Responses            ← Outbound DTO records returned to clients
```

**Key design decisions:**

- **Repository pattern with a generic base.** `BaseRepository<TEntity, TRepository>` implements `CreateAsync`, `ExistsAsync`, `GetSingleOrDefaultAsync`, `GetAllAsync`, `Update`, and `Delete`. Concrete repositories (e.g. `AccountRepository`) inherit from it and are registered as scoped services. This keeps data access consistent and testable.

- **Unit-of-Work via `TransactionManager`.** Database transactions are managed by `ITransactionManager`, which wraps `IDbContextTransaction`. Services call `BeginTransactionAsync`, `SaveChangesAsync` (for intermediate saves within a transaction), and `CommitTransactionAsync`. If anything throws, the manager rolls back automatically. This prevents partial writes.

- **FluentResults for business errors.** Controllers never throw for expected error conditions. Services return `Result` or `Result<T>`, and the `BaseController.HandleFailure` method inspects error metadata keys (`NotFound`, `Conflict`) to choose the right HTTP status code without duplicate branching logic.

- **Infrastructure behind service interfaces.** Controllers only translate between HTTP and service calls. Outgoing email is sent by `ResendEmailClient`, which wraps the Resend SDK and builds the verification and password-reset links from the frontend options. Clients are gateways to external systems, not business services: they do not inherit `BaseService` or implement `IBaseService`, so they cannot be exposed through a controller. `UserService` depends on `IEmailClient` like it depends on a repository, and dispatches the email after the token is committed, so plain one-time tokens never leave the service layer.

- **Background worker for the exchange rates.** `ExchangeRateWorker` is a hosted `BackgroundService` registered in `Program.cs`. It starts after the migrations have been applied, updates the rates once right away, then every `ExchangeRates:RefreshIntervalHours` hours (a `PeriodicTimer`). Each run creates its own service scope and calls `IExchangeRateService.UpdateExchangeRatesAsync`, which fetches the euro rates of the last `ExchangeRates:BackfillDays` days through `IExchangeRateClient` (`FrankfurterExchangeRateClient`, a typed `HttpClient` with a configured timeout) and stores only the rows that are missing. The published rates never change, so a run is idempotent, and a missed run or a restart is covered by the backfill window. Like the other services, the service does not throw for expected failures: an unreachable API, a timeout or a response in an unexpected format is logged and returned as a failed `Result`. The worker logs a failed result as a warning, and also catches any unexpected exception (for example a database error), because an exception escaping a `BackgroundService` would stop the whole application. The health check does not depend on the external API, so an outage of Frankfurter never makes the API unhealthy.

- **Centralised exception middleware.** `ExceptionHandlingMiddleware` sits at the top of the pipeline and catches any unhandled exception, logging it and returning a structured `ProblemDetails` JSON response with status 500. In Development mode the actual exception message is included; in production a generic message is used.

- **No-tracking by default.** The `DbContext` is configured with `QueryTrackingBehavior.NoTracking` globally. Tracking is only enabled explicitly (via `asTracking: true`) in the handful of places where EF Core change tracking is needed (e.g. updating a user's password hash in place).

- **Strongly-typed configuration.** Each configuration section (JWT, token expirations, frontend URLs, exchange rates, SecureStore paths) is bound to a dedicated options class (e.g. `JsonWebTokenOptions`) and injected via `IOptions<T>`. Data annotations on these classes cause the application to fail fast at startup if required values are missing.

### 3.2 Frontend Architecture

The frontend is an Angular 22 application organized around feature modules with lazy loading.

```
src/app/
├── core/               ← Singleton services, guards, interceptors, models, enums
│   ├── enums/          ← Mirrors of backend enums (CurrencyCode, Unit, UnitCategory)
│   ├── guards/         ← authGuard, noAuthGuard, adminGuard (route protection)
│   ├── interceptors/   ← sessionInterceptor (JWT injection + silent token refresh)
│   ├── models/         ← Request/response TypeScript interfaces
│   └── services/       ← AccountService, CategoryService, ItemService,
│                           SessionService, TransactionService, UserService, ApiErrorService
│
├── accounts/           ← Account list, transactions page, create/update/delete dialogs
├── admin/              ← Global category management (admin-only)
├── auth/               ← Login, register, forgot-password, reset-password, verify-email
├── categories/         ← Personal category list and dialogs
├── items/              ← Item list, item detail (with Chart.js chart), dialogs
└── shared/             ← Shared components (Navbar)
```

**Key design decisions:**

- **Lazy-loaded feature modules.** Each feature area is a separate Angular module loaded on demand via `loadChildren`. This keeps the initial bundle small; the router only downloads a module's code when the user navigates to it.

- **Route guards for access control.** `authGuard` checks whether a JWT is held in memory (restored from the refresh token cookie by an app initializer before the first navigation) before allowing access to any authenticated route. `adminGuard` additionally decodes the JWT payload client-side and checks the role claim, redirecting non-admins to the login page. `noAuthGuard` prevents already-authenticated users from seeing the auth pages.

- **Silent token refresh in the interceptor.** `sessionInterceptor` attaches the in-memory JWT as a `Bearer` token to every outgoing request (except the `/sessions` endpoints, which authenticate with the refresh token cookie). On receiving a 401, it calls `SessionService.refresh()`, which sends the `HttpOnly` refresh token cookie (`withCredentials`) and receives a new JWT and a rotated cookie, then retries the original request. `SessionService` shares the in-flight refresh (`shareReplay(1)`), so if multiple requests 401 simultaneously, or the startup restore is still running, only one refresh call is made and all callers wait for it. This matters because each refresh token is single-use.

- **Server-side error mapping via `ApiErrorService`.** The backend returns `ValidationProblemDetails` with a map of property names to error messages. `ApiErrorService.applyErrors` walks that map, resolves both flat keys (`"Email"`) and nested array paths (`"Items[0].ItemId"`) to the matching `AbstractControl`, and calls `setErrors({ serverError: message })` on it. This keeps all validation feedback inside the reactive form without any frontend validators.

- **Runtime configuration instead of build-time URLs.** Services build their URLs from `environment.apiUrl`, which both environment files read from the global that `/config.js` sets (`src/environments/runtime-config.ts`). The web container renders `config.js` and its nginx configuration from `API_URL` at start-up (`Frontend/nginx/40-pocketadvisor-runtime-config.sh`) and refuses to start with a missing or malformed URL. `environment.ts` (development build and unit tests) falls back to the local backend. `environment.prod.ts` throws if `config.js` set no URL. The `BUILD_CONFIGURATION` build argument only selects optimisation and source maps.

- **Signals for component state.** Pages use `signal()` for loading flags, data arrays, and selected IDs, and `computed()` for derived values. This makes data flow explicit and avoids `ngOnChanges` boilerplate.

---

## 4. Data Model

```
User
 ├── id (PK, UUID)
 ├── email (unique)
 ├── passwordHash
 ├── isEmailVerified
 ├── role (Administrator | User)
 ├── Accounts[]
 ├── Categories[]
 ├── Items[]
 └── Tokens[]

Account
 ├── id (PK, UUID)
 ├── name (unique per user)
 ├── balance (decimal 18,2)
 ├── currencyCode (ISO 4217 numeric enum)
 └── userId (FK → User)

Category
 ├── id (PK, UUID)
 ├── name (unique per userId / globally when userId is null)
 └── userId (FK → User, nullable — null means global)

Item
 ├── id (PK, UUID)
 ├── name (unique per user)
 ├── unitCategory (Uncategorized | Length | Mass | Area | Volume | Time | Energy | DataSize)
 └── userId (FK → User)

Transaction
 ├── id (PK, UUID)
 ├── occurredAt (UTC datetime)
 ├── categoryId (FK → Category, Restrict on delete)
 ├── fromAccountId (FK → Account, nullable — null means income)
 ├── toAccountId (FK → Account, nullable — null means expense)
 ├── exchangeRate (decimal 18,10, nullable — set only on transfers between accounts of different currencies)
 └── TransactionItems[]

TransactionItem  (composite PK: transactionId + itemId)
 ├── transactionId (FK → Transaction, Cascade on delete)
 ├── itemId (FK → Item, Restrict on delete)
 ├── totalPrice (decimal 18,2)
 └── amount (Quantity value object: value decimal 18,6 + unit enum)

ExchangeRate  (composite PK: base + target + date)
 ├── base (ISO 4217 numeric enum — always EUR, the base of the ECB reference rates)
 ├── target (ISO 4217 numeric enum)
 ├── date (date of publication, no rows for weekends and bank holidays)
 └── rate (decimal 18,6 — units of target worth one unit of base)

Token
 ├── id (PK, UUID)
 ├── hash (HMACSHA256, base-64, unique)
 ├── expiryAt (UTC datetime)
 ├── type (EmailVerification | PasswordReset | Refresh)
 └── userId (FK → User, Cascade on delete)
```

**Transaction semantics:**

| `fromAccountId` | `toAccountId` | Meaning |
|---|---|---|
| set | null | Expense (money leaves an account) |
| null | set | Income (money enters an account) |
| set | set | Transfer between two accounts |

`ExchangeRate` rows are written only by the background worker and are not exposed through the API. Only euro-based rates are stored, the rate between two other currencies is derived from their euro rates. Currencies of the ECB data that `ECurrencyCode` does not define are skipped, and currencies that the ECB does not publish have no rows at all.

**Transfers between currencies:** the item prices of a transaction are always in the currency of its source account (or of the destination account for an income). A transfer between accounts of different currencies must carry an `exchangeRate`: the number of destination currency units worth one source currency unit, which is stored on the transaction. The source account loses the prices unchanged, and the destination account receives each price multiplied by the stored rate, rounded to two decimal places (PostgreSQL rounds a half away from zero). Storing the rate instead of looking it up when the balance is calculated keeps past balances fixed when new rates arrive, and still lets an item be removed from the transfer later. The stored ECB rates are only a suggestion: `GET /api/exchange-rates` derives the rate of the transfer's date from the euro rates of the same day (or, for weekends, bank holidays and today's not yet published rate, of the nearest earlier day that has both currencies, at most `ExchangeRates:MaxRateAgeDays` days back), and the frontend fills it into the rate field, but the user can enter the rate their bank actually applied. A cross-currency transfer without a rate is rejected with `400 Bad Request`, and so is a rate on any other transaction (an income, an expense, or a transfer in one currency). The rate must be positive and fit the stored precision (`decimal 18,10`: 8 digits before and 10 after the decimal point).

The `Quantity` value object stored in `TransactionItem.Amount` is a fully comparable, hashable type that supports cross-unit comparison within the same physical category (e.g. grams vs kilograms) using conversion factors defined in enum extensions.

---

## 5. API Reference

All endpoints are prefixed with `/api`, except the infrastructure health check endpoint (see [Health](#health)). Authenticated endpoints require an `Authorization: Bearer <jwt>` header. The application only exposes the Swagger JSON document and UI in the development environment.

### Sessions

| Method | Path | Auth | Description |
|---|---|---|---|
| POST | `/api/sessions/login` | None | Authenticate; returns the JWT in the body and sets the refresh token cookie |
| POST | `/api/sessions/refresh` | Refresh token cookie | Rotate the refresh token cookie; returns a new JWT in the body |
| POST | `/api/sessions/logout` | Refresh token cookie (optional) | Revoke the refresh token and clear its cookie; always `204 No Content` |

The refresh token never appears in a request or response body. It is exchanged only through the `PocketAdvisor.RefreshToken` cookie (`HttpOnly; Secure; SameSite=Strict; Path=/api/sessions`), so the browser sends it to the session endpoints only, and the frontend must call them with `withCredentials: true`.

### Users

| Method | Path | Auth | Description |
|---|---|---|---|
| POST | `/api/users` | None | Register a new user; triggers verification email |
| POST | `/api/users/verify-email` | None | Verify email using a one-time token |
| POST | `/api/users/forgot-password` | None | Send a password-reset email |
| POST | `/api/users/resend-verification` | None | Send a new verification email, revoking the earlier links |
| POST | `/api/users/reset-password` | None | Reset password using a one-time token |

### Accounts

| Method | Path | Auth | Description |
|---|---|---|---|
| GET | `/api/accounts` | User | List all accounts for the current user |
| POST | `/api/accounts` | User | Create a new account |
| PATCH | `/api/accounts/{id}/name` | User | Rename an account |
| DELETE | `/api/accounts/{id}` | User | Delete an account |

### Categories

| Method | Path | Auth | Description |
|---|---|---|---|
| GET | `/api/categories` | User | List all categories visible to the current user (personal + global) |
| POST | `/api/categories/personal` | User | Create a personal category |
| PATCH | `/api/categories/personal/{id}/name` | User | Rename a personal category |
| DELETE | `/api/categories/personal/{id}` | User | Delete a personal category |
| POST | `/api/categories/global` | Admin | Create a global category |
| PATCH | `/api/categories/global/{id}/name` | Admin | Rename a global category |
| DELETE | `/api/categories/global/{id}` | Admin | Delete a global category |

### Exchange rates

| Method | Path | Auth | Description |
|---|---|---|---|
| GET | `/api/exchange-rates?from={code}&to={code}&date={yyyy-MM-dd}` | User | Suggest the rate between two currencies (ISO 4217 numeric codes) for a date from the stored ECB rates. |

### Items

| Method | Path | Auth | Description |
|---|---|---|---|
| GET | `/api/items` | User | List all items for the current user |
| POST | `/api/items` | User | Create a new item |
| PATCH | `/api/items/{id}/name` | User | Rename an item |
| DELETE | `/api/items/{id}` | User | Delete an item |

### Transactions

| Method | Path | Auth | Description |
|---|---|---|---|
| GET | `/api/transactions?accountId={id}` | User | List transactions for an account |
| GET | `/api/transactions?itemId={id}` | User | List transactions that include an item |
| POST | `/api/transactions` | User | Create a transaction with its items |
| DELETE | `/api/transactions/{id}` | User | Delete a transaction and all its items |
| DELETE | `/api/transactions/{transactionId}/items/{itemId}` | User | Remove a single item from a transaction (not allowed if it is the last item) |

### Health

| Method | Path | Auth | Description |
|---|---|---|---|
| GET | `/health` | None | Runs every registered health check, including database reachability (with a 3-second timeout); returns `200 Healthy` or `503 Unhealthy` |
| GET | `/health/live` | None | Runs no health check; returns `200 Healthy` as long as the process answers HTTP requests |
| GET | `:9464/metrics` | None (not published) | The metrics in the Prometheus text format, served only on the metrics port (`Telemetry:MetricsPort`); every other path on that port, and `/metrics` on the API port, returns `404` |

The health check endpoints are intended for infrastructure, not for the frontend, so they are not part of the Swagger document. `/health` is the Docker Compose health check and the Kubernetes readiness probe: an instance that cannot reach the database stops receiving traffic. `/health/live` is the Kubernetes liveness probe: a database outage must not restart the API pods, because a restart does not fix the database and every pod would restart at the same time.

---

## 6. Authentication & Security

### Token lifecycle

1. On **login**, the backend issues a short-lived JWT (15 minutes), returned in the response body, and a long-lived refresh token (14 days), set as an `HttpOnly; Secure; SameSite=Strict` cookie scoped to `/api/sessions` and expiring together with the token.
2. The refresh token is stored only as an HMACSHA256 hash in the `Tokens` table. The plain value is sent to the client once, in the cookie, and never stored server-side. The frontend keeps the JWT only in memory and never sees the refresh token, so an XSS payload can read neither from browser storage.
3. When the application starts (including after a page reload), and whenever the JWT expires, the frontend calls `POST /api/sessions/refresh`. The old refresh token is deleted and a new one is issued in a new cookie (token rotation). If the refresh token is expired, unknown or absent, the endpoint returns `400` and clears the cookie, and the user is logged out.
4. On **logout**, `POST /api/sessions/logout` deletes the refresh token from the database and clears the cookie. This has to happen on the server, because JavaScript cannot remove an `HttpOnly` cookie.
5. Password reset and email verification tokens follow the same hash-only storage pattern, each with its own HMAC secret to prevent cross-type forgery.

### JWT claims

| Claim | Value |
|---|---|
| `sub` | User GUID |
| `role` | `"Administrator"` or `"User"` |
| `iss` | Configured issuer URL |
| `aud` | Configured audience URL |
| `nbf` / `exp` | Issued-at / expiry |

### Password security

Passwords are hashed with ASP.NET Core Identity's `PasswordHasher<T>`, which uses PBKDF2-SHA512 with a random salt. On successful login, if the hasher detects that the stored hash uses an older format, it rehashes the password transparently and updates the database.

### CORS

A global CORS policy is registered that allows requests only from the configured frontend base URL. All other origins are rejected.

### Rate limiting

The anonymous authentication endpoints are protected by the ASP.NET Core rate limiting middleware. Two named policies are registered, both using a **sliding window** partitioned by the caller's IP address:

| Policy | Endpoints | Default limit |
|---|---|---|
| `PocketAdvisorAuthenticationRateLimiterPolicy` | `POST /api/sessions/login`, and every `/api/users` endpoint (register, verify-email, forgot-password, resend-verification, reset-password) | 5 requests / 60 s |
| `PocketAdvisorRefreshRateLimiterPolicy` | `POST /api/sessions/refresh`, `POST /api/sessions/logout` | 30 requests / 60 s |

The refresh endpoint is more permissive because the Angular interceptor calls it automatically whenever a JWT expires, so several users sharing a single NAT address would otherwise exhaust a strict limit through normal use. The limits are read from the `RateLimiting` section of `appsettings.json` at startup, where a missing or non-positive value aborts startup. The window is divided into six segments, and queueing is disabled so that excess requests are rejected immediately rather than delayed.

A rejected request receives `429 Too Many Requests` with an RFC 9457 `ProblemDetails` body and a `Retry-After` header.

> **Deployment note.** The partition key is `HttpContext.Connection.RemoteIpAddress`. Behind a reverse proxy or load balancer this is the proxy's own address, which would place every caller into a single partition. Such a deployment must additionally enable `ForwardedHeadersMiddleware` so that the original client address is restored.

### Secret management

Sensitive values (JWT signing key, HMAC secrets for the three token types, Resend API key) are stored in an encrypted `secrets.bin` file managed by the SecureStore library, with the decryption key in a separate `secrets.key` file. The encrypted `secrets.bin` store is committed to source control, which is SecureStore's intended usage model. The `secrets.key` file is excluded via `.gitignore` (`*.key`) and must be shared only through a secure out-of-band channel. If the key is compromised, every secret in the store must be rotated. When the backend runs in Docker, neither file is part of the image: both are excluded from the build context by `.dockerignore` and mounted into the container at runtime as Compose secrets.

Secrets have a life cycle, not only a storage place. The README (section 5.9) lists every secret, where it lives and who reads it, and describes how each is rotated and what to do after a leak: revoke at the issuer first, because deleting a value from Git does not make it safe again. No CI job uses repository secrets: the jobs use throwaway stores and passwords, and the published images carry signed attestations made with the OIDC identity of the run, so there is no stored signing key. Two automated checks back this up. The secret scan reads not only the files of a commit but every file version in the Git history (a deleted secret is still in every clone), and it has a negative control that must find a key committed and deleted again. A rotation drill in the Kind deployment job replaces the token secrets of the `dev` environment and checks both sides: the token from before is rejected (401) and a new login works (200), because a new token that works would also be accepted by a rotation that changed nothing.

---

## 7. Functional Requirements

### User management

- A visitor can register with an email address and password. Registration sends a verification email.
- A user must verify their email before they can log in.
- A user can request a password-reset email. The reset link is valid for 30 minutes.
- Authenticated sessions are maintained with a JWT (15-minute lifetime) that is silently refreshed using a rotating refresh token (14-day lifetime).

### Account management

- A user can create multiple named accounts, each with a starting balance and a currency (any ISO 4217 currency).
- Account names must be unique per user.
- A user can rename or delete any of their own accounts.

### Category management

- An administrator can create, rename, and delete global categories visible to all users.
- A user can create, rename, and delete their own personal categories.
- A user sees both global and personal categories when creating a transaction.
- Global categories cannot be deleted while they are referenced by a transaction (database-level restrict).

### Item management

- A user can create named items, each assigned to a unit category (e.g. Mass, Volume, Time).
- Item names must be unique per user.
- A user can rename or delete any of their own items.
- Items cannot be deleted while they are referenced by a transaction (database-level restrict).

### Transaction management

- A user can create a transaction by specifying:
  - The date and time it occurred.
  - A category (global or personal).
  - A source account (null for income), a destination account (null for expense), or both (transfer).
  - One or more items, each with a total price and a quantity (value + unit).
- A transfer between accounts of different currencies needs an exchange rate.
- A user can view all transactions for a given account, or all transactions that include a given item.
- A user can delete an entire transaction (including all its items).
- A user can remove a single item from a transaction, provided it is not the only item.

### Item detail / analytics

- A user can open a detail view for any item, which shows:
  - Every transaction that includes that item, sorted chronologically.
  - A line chart of spending on that item over time (aggregated by day).
  - A grand total (shown only when all transactions share the same currency).
  - The expandable list of items within each transaction.

### Admin panel

- An administrator has access to a dedicated admin section for managing global categories, inaccessible to regular users.

---

## 8. Non-Functional Requirements

### REST compliance

The API is designed to conform to REST principles:

- Resources are identified by URL nouns (`/api/accounts`, `/api/transactions/{id}`).
- HTTP methods are used semantically: `GET` for retrieval, `POST` for creation, `PATCH` for partial update, `DELETE` for removal.
- HTTP status codes are used accurately: `201 Created` for new resources, `204 No Content` for successful mutations that return nothing, `400 Bad Request` with a `ValidationProblemDetails` body for validation failures, `401 Unauthorized` for missing/invalid tokens, `403 Forbidden` for role violations, `404 Not Found` for missing resources, `409 Conflict` for constraint violations, `429 Too Many Requests` when a rate limit is exceeded, `500 Internal Server Error` for unexpected failures.
- The API is stateless: all authentication state is carried in the JWT on each request, with no server-side session.

### Security

- Passwords are never stored in plain text.
- Sensitive tokens (refresh, email verification, password reset) are stored only as HMAC hashes; the plain values are transmitted once and immediately discarded server-side.
- All secrets (signing keys, HMAC keys, API keys) are stored in an encrypted file outside the application's configuration JSON.
- JWTs have a short 15-minute expiry to limit the window of exposure if intercepted.
- Neither token is persisted in browser storage: the JWT lives only in memory, and the refresh token is an `HttpOnly; Secure; SameSite=Strict` cookie scoped to `/api/sessions`. An injected script therefore cannot exfiltrate the long-lived refresh token, and `SameSite=Strict` keeps cross-site requests from using the cookie (CSRF).
- CORS restricts the browser origins that can call the API.
- The frontend container sends a Content-Security-Policy that only allows scripts from the application itself and jsDelivr (Chart.js), and network calls only to the application and the API (rendered into the nginx configuration at build time from the same environment file as the bundle, so the two cannot diverge), which limits what an injected script could load or where it could send data. It also sends `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY` (together with `frame-ancestors 'none'` against clickjacking), `Referrer-Policy: no-referrer` (the email verification and password reset links carry their tokens in the URL) and a restrictive `Permissions-Policy`.
- Both application containers run as non-root users.
- The anonymous authentication endpoints are rate limited per IP address, so credential brute-forcing, one-time-token guessing and password-reset email flooding are throttled before they reach the service layer.
- Every pull request and every push to `main` or `dev` is scanned for committed secrets, in the files and in the whole Git history, and every built image is inventoried (SBOM) and scanned for known vulnerabilities; CRITICAL and HIGH findings block the pipeline unless a documented, expiring exception accepts them.
- A verdict is not permanent: every day the images that `dev` and `staging` run are pulled by digest, their signed build provenance is verified, and they are inventoried and scanned again with the current vulnerability database and the same policy, so an advisory published after the build is noticed.

### Error handling

- All unhandled server exceptions are caught by middleware and returned as RFC 9457 `ProblemDetails` JSON, preventing stack trace leakage in production.
- Validation errors are returned as `ValidationProblemDetails` with a per-field error map, which the frontend maps directly onto reactive form controls.
- Business errors (not-found, conflict) are expressed as typed result metadata, not exceptions, ensuring consistent HTTP status codes without duplicated conditional logic.

### Observability

The full measurement contract, the SLOs and the runbooks are in [OBSERVABILITY.md](OBSERVABILITY.md).

- **Metrics.** The API exports the RED metrics of every route (`http_server_request_duration_seconds` by route template, method and status code), its connections, the rate limiter decisions, its calls to the external APIs, the resources of the .NET runtime, and the outcome and last success of the exchange rate worker, in the Prometheus format on a separate metrics port that only Prometheus reaches. Labels only have bounded values: route templates, never paths or identifiers.
- **Logs.** All layers write structured log messages via `ILogger<T>` with source-generated `LoggerMessage` methods, as one JSON object per line on the console, including the logging scopes. Every finished request is one event with the method, the route template, the status code, the duration and the trace ID, without the path, its identifiers or the query string.
- **Correlation.** The W3C trace ID of a request is in every log event of the request and in the `traceId` of its problem details response, so a reported error leads to its log events.
- **SLIs and SLOs.** Availability (99.5% of the API requests without 5xx), latency (99% within 0.5 s) and the freshness of the exchange rates (99% of the time at most 12 hours old), over a rolling 30-day window, computed by Prometheus recording rules. Multi-window burn rate alerts with a runbook each, and an error budget policy decided in advance.
- **Dashboards.** Two provisioned, read-only Grafana dashboards: the service overview and the SLOs with their error budgets.
- Every exchange rate update logs the number of newly stored rates and the date of the newest one. If the newest stored rate is older than `ExchangeRates:MaxRateAgeDays` days, a warning is logged, and the freshness SLI shows a worker that keeps failing even though the API itself stays healthy.

### Scalability considerations

- The Helm chart runs exactly one API replica, and its values schema does not allow more, because the rate limiter keeps its counters in memory, so every replica would allow the full limit again. The web Deployment can be scaled freely.
- The exchange rate worker runs in every API instance. With more than one replica every instance fetches the same rates. This is harmless, because a run only inserts missing rows and a duplicate insert fails on the composite primary key, is logged by the worker and is retried at the next interval, but a dedicated worker or a scheduled job would avoid the duplicate requests.
- The no-tracking default for EF Core queries avoids unnecessary object graph materialization, reducing memory pressure under load.
- Lazy-loaded frontend modules keep the initial JavaScript payload small, improving time-to-interactive for first-time visitors.
- Chart.js is loaded from a CDN rather than bundled, further reducing the application bundle size.
- nginx compresses the text responses with gzip and serves the content-hashed bundle files with a one-year `immutable` cache, so returning visitors only download `index.html` and the files that changed in a new release.

### Developer experience

- Automatic EF Core migrations are applied on startup, so the database schema is always in sync with the code after a deployment.
- The whole application (database, API and frontend) can be started with a single `docker compose up -d --build --wait` command; `.env.example` documents every required setting.
- In Development mode, a `DataSeeder` populates the database with realistic test data (two users, multiple accounts, categories, items, and 32 transactions) if no data exists, enabling immediate exploration without manual setup.
- Swagger UI is available in the development environment for API exploration. Outside development neither the UI nor the generated `swagger.json` is served, so the API surface is not published in production.
- Prettier enforces consistent code formatting across the frontend without developer configuration.
- The frontend static checks are available as npm scripts (`format:check`, `lint`, `audit:prod`), so they run the same way locally and in CI.
- Central package version management (`Directory.Packages.props`) ensures all backend projects use identical dependency versions.
- Shared build settings in `Backend/Directory.Build.props` turn on the .NET analyzers, enforce the `.editorconfig` code style during the build, and enable NuGet lock files and vulnerability audit for every backend project, so a new project inherits the static checks automatically.
- The Dockerfile lint (`hadolint`) runs from the repository root with a single `docker run` command and the shared `.hadolint.yaml`, so it needs no local installation and runs the same way locally and in CI.
- The CI pipeline runs the same commands as the documented local checks, so a change that passes them locally also passes the static-check jobs. The security gate can be run and tested locally with Python alone, because it only uses the standard library.
