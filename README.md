# PocketAdvisor

[![CI on main](https://img.shields.io/github/actions/workflow/status/CodeCameleon/PocketAdvisor/ci.yml?branch=main&event=push&label=CI%20%C2%B7%20main&logo=github)](https://github.com/CodeCameleon/PocketAdvisor/actions/workflows/ci.yml?query=branch%3Amain+event%3Apush)
[![CI on dev](https://img.shields.io/github/actions/workflow/status/CodeCameleon/PocketAdvisor/ci.yml?branch=dev&event=push&label=CI%20%C2%B7%20dev&logo=github)](https://github.com/CodeCameleon/PocketAdvisor/actions/workflows/ci.yml?query=branch%3Adev+event%3Apush)

[![Latest release](https://img.shields.io/github/v/tag/CodeCameleon/PocketAdvisor?sort=semver&label=release&logo=semanticrelease)](https://github.com/CodeCameleon/PocketAdvisor/tags)
[![License](https://img.shields.io/github/license/CodeCameleon/PocketAdvisor)](LICENSE)

[![.NET SDK](https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fraw.githubusercontent.com%2FCodeCameleon%2FPocketAdvisor%2Fmain%2FBackend%2Fglobal.json&query=%24.sdk.version&label=.NET%20SDK&logo=dotnet&color=512BD4)](Backend/global.json)
[![TypeScript](https://img.shields.io/github/package-json/dependency-version/CodeCameleon/PocketAdvisor/dev/typescript?filename=Frontend%2Fpackage.json&logo=typescript&color=3178C6)](Frontend/package.json)
![PostgreSQL 19](https://img.shields.io/badge/PostgreSQL-19-4169E1?logo=postgresql&logoColor=white)

![Docker Compose](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white)
![Kubernetes: Kind + Helm](https://img.shields.io/badge/Kubernetes-Kind%20%2B%20Helm-326CE5?logo=kubernetes&logoColor=white)
![GitOps: Argo CD](https://img.shields.io/badge/GitOps-Argo%20CD-EF7B4D?logo=argo&logoColor=white)
![IaC: OpenTofu](https://img.shields.io/badge/IaC-OpenTofu-FFDA18?logo=opentofu&logoColor=black)
![Observability: Prometheus + Grafana + Loki](https://img.shields.io/badge/observability-Prometheus%20%2B%20Grafana%20%2B%20Loki-E6522C?logo=prometheus&logoColor=white)

![Secret scan: Trivy](https://img.shields.io/badge/secret%20scan-Trivy-1904DA?logo=trivy)
![Dockerfile lint: hadolint](https://img.shields.io/badge/Dockerfile%20lint-hadolint-2496ED?logo=docker&logoColor=white)
![Load test: k6](https://img.shields.io/badge/load%20test-k6-7D64FF?logo=k6&logoColor=white)
![Actions pinned by SHA](https://img.shields.io/badge/actions-pinned%20by%20SHA-2088FF?logo=githubactions&logoColor=white)

A personal finance management web app for tracking income, expenses, and transfers across multiple accounts.

## Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download)
- [Node.js 26 and npm 11+](https://nodejs.org) (the version is in `Frontend/.nvmrc`, so `nvm use` or `fnm use` in `Frontend/` picks it)
- [Docker Desktop](https://www.docker.com/products/docker-desktop) (for the database and, optionally, the containerized backend and frontend)
- For the Kubernetes environments only ([6](#6-kubernetes-kind-and-helm)): [kind](https://kind.sigs.k8s.io/docs/user/quick-start/#installation) v0.33.0, [kubectl](https://kubernetes.io/docs/tasks/tools/) 1.37 and [Helm](https://helm.sh/docs/intro/install/) v4.3, and a bash shell. Argo CD ([7](#7-continuous-delivery-with-argo-cd-gitops)) is installed into the cluster and needs no local tool of its own
- For the infrastructure as code ([9](#9-infrastructure-as-code-opentofu)): [OpenTofu](https://opentofu.org/docs/intro/install/) 1.12
- For the load tests ([10.1](#101-load-tests)): [k6](https://grafana.com/docs/k6/latest/set-up/install-k6/) 2.4

---

## 1. Database

All commands in this section are run from the root of the repository.

### 1.1 Create the environment file

Docker Compose reads its settings from a `.env` file, which is excluded via `.gitignore`. Create it from the committed template and replace the placeholder values:

```bash
cp .env.example .env
```

The comments in `.env.example` describe every variable and which other settings they have to match.

### 1.2 Start the database

```bash
docker compose up -d --wait db
```

`--wait` returns once the database health check passes. Only the `db` service is started here; `docker compose up` without a service name would also start the containerized backend and frontend (see [2.5](#25-run-the-backend-in-docker-alternative-to-24) and [3.3](#33-run-the-frontend-in-docker-alternative-to-32)).

The backend connects on `localhost:5432` by default. The port is published on the loopback interface (`127.0.0.1`) only, so the database is not reachable from other machines on the network.

The database runs PostgreSQL 19, and the `db_data` volume is mounted at `/var/lib/postgresql`, where PostgreSQL 18 and later keep their data in a version-specific subdirectory. A volume created by the earlier PostgreSQL 17 setup cannot be used by it: the data is in the old layout, and a new major version cannot read it without `pg_upgrade` anyway. If the database container does not become healthy, recreate the volume with `docker compose down -v` and start again. This deletes the local data; in Development the seed data is inserted again at the next start of the backend.

---

## 2. Backend

All commands below should be run from the `Backend/PocketAdvisor.WebApplication/` directory.

### 2.1 Install the SecureStore CLI

```bash
dotnet tool install --global SecureStore.Client
```

### 2.2 Obtain the key file (existing store)

The encrypted secrets store (`secrets.bin`) is committed to the repository. Only the decryption key (`secrets.key`) is excluded via `.gitignore`.

If you are joining the existing project, ask the project owner for `secrets.key` through a secure out-of-band channel. Place it next to `secrets.bin` in this directory. The store is then ready to use, so skip to [2.4](#24-run-the-backend).

> **Never commit `secrets.key`.** If the key is ever exposed, rotate every secret in the store. Old ciphertext remains in git history and can be decrypted with the leaked key.

### 2.3 Create your own store (independent setup only)

Follow this step only if you don't have access to the shared key, for example on a fork or a fully independent environment. Creating a new store **overwrites** the committed `secrets.bin`, so do not commit the result back to the shared repository.

```bash
SecureStore create ./secrets.bin --keyfile ./secrets.key
```

Then populate the required secrets. The database credentials must match the values in `.env` (or your Docker setup):

```bash
SecureStore --store ./secrets.bin --keyfile ./secrets.key set "ConnectionStrings:DefaultUsername" "<POSTGRES_USER>"
SecureStore --store ./secrets.bin --keyfile ./secrets.key set "ConnectionStrings:DefaultPassword" "<POSTGRES_PASSWORD>"
SecureStore --store ./secrets.bin --keyfile ./secrets.key set "Resend:ApiKey" "<your-resend-api-key>"
SecureStore --store ./secrets.bin --keyfile ./secrets.key set "TokenSecrets:EmailVerification" "<random-secret>"
SecureStore --store ./secrets.bin --keyfile ./secrets.key set "TokenSecrets:JsonWeb" "<random-secret>"
SecureStore --store ./secrets.bin --keyfile ./secrets.key set "TokenSecrets:PasswordReset" "<random-secret>"
SecureStore --store ./secrets.bin --keyfile ./secrets.key set "TokenSecrets:Refresh" "<random-secret>"
```

The host, port, and database name are already configured in `appsettings.Development.json` and match the Docker defaults — no changes needed there unless you deviate from them.

### 2.4 Run the backend

```bash
dotnet run
```

The API starts on `http://localhost:5078`. Migrations are applied automatically on startup. In Development mode, seed data (two users, sample accounts, categories, items, and transactions) is inserted if the database is empty.

Once started, a background worker fetches the daily euro reference rates of the last 30 days from the Frankfurter API (`https://api.frankfurter.dev/v1/`) and then refreshes them every 6 hours, so the API needs outbound HTTPS access. Without it the API still starts and stays healthy, the failed updates are logged and retried. The `ExchangeRates` section of `appsettings.json` holds the URL, the backfill window, the interval and the timeout.

**Seed credentials:**

| Role | Email | Password |
|---|---|---|
| Administrator | `admin@pocketadvisor.dev` | `Admin12!` |
| User | `user@pocketadvisor.dev` | `User123!` |

Swagger UI is available at `http://localhost:5078/swagger`.

The metrics of the API are served in the Prometheus format on a port of their own, `http://localhost:9464/metrics`, and the API port does not serve them. The logs are written to the console as one JSON object per line. Both are explained in [8](#8-observability).

### 2.5 Run the backend in Docker (alternative to 2.4)

The backend can also run as a container next to the database. The image is built from `Backend/Dockerfile` and contains no secrets: `secrets.bin` and `secrets.key` (see [2.2](#22-obtain-the-key-file-existing-store) / [2.3](#23-create-your-own-store-independent-setup-only)) are mounted into the container at runtime as Compose secrets, so the key file has to be in place before the first start.

Stop `dotnet run` first, because both use host port `5078`. Then, from the root of the repository:

```bash
docker compose up -d --build --wait api
docker compose ps
curl -i http://localhost:5078/health
```

`--wait` returns once the database and the API report healthy. The API container only starts after the database is healthy, then applies the migrations and, in Development, the seed data exactly as in 2.4.

The following variables in `.env` affect the backend container (all optional):

| Variable | Default | Purpose |
|---|---|---|
| `APP_VERSION` | `development` | Image tag (`pocketadvisor-api:<version>`, `pocketadvisor-web:<version>`) and the version recorded in the images |
| `API_METRICS_PORT` | `9464` | Host port of the metrics port of the API (`/metrics` only), published on `127.0.0.1` only. Prometheus reaches the API inside the Compose network instead ([8](#8-observability)). |
| `API_PORT` | `5078` | Host port of the API, published on `127.0.0.1` only (the container listens on `8080`). The frontend container gets the matching API URL automatically. For the development server, update `Frontend/src/runtime-config/config.js` as well. |
| `ASPNETCORE_ENVIRONMENT` | `Production` | `.env.example` sets `Development` for local work, which enables Swagger, the data seeding (with the publicly known seed credentials) and detailed error messages. Never use it for a deployment. |

The container reaches the database as `db:5432` on the Compose network, and its health check calls `GET /health` from inside the container. The API runs as the non-root `app` user (UID `1654`); on a Linux host, `secrets.key` must be readable by that user, since Compose secrets are bind mounts.

To stop the containers without losing the database data (this also stops the frontend container, if it runs):

```bash
docker compose down
```

The data is kept in the `db_data` named volume. `docker compose down -v` would delete it as well.

### 2.6 Static checks

Run these from the `Backend/` directory. The CI pipeline ([section 5](#5-continuous-integration)) runs the same commands, so a change that passes them locally also passes its backend static-check job. Every warning is treated as an error, so the build fails on any analyser or code style finding.

```bash
dotnet restore --locked-mode
dotnet format --verify-no-changes --no-restore
dotnet build --no-restore -c Release
```

`dotnet format` without `--verify-no-changes` fixes the findings it can. After adding, removing or updating a package in `Directory.Packages.props`, run a plain `dotnet restore` to update the lock files and commit them together with the change.

### 2.7 Unit tests

The unit tests are in the `PocketAdvisor.UnitTests` project and use [NUnit](https://nunit.org) and [Moq](https://github.com/devlooped/moq). Run them from the `Backend/` directory. They need neither the database nor the secrets, so they run without the setup of 2.1–2.3. The CI pipeline ([section 5](#5-continuous-integration)) runs the same command.

```bash
dotnet test PocketAdvisor.UnitTests/PocketAdvisor.UnitTests.csproj -c Release -- RunConfiguration.TreatNoTestsAsError=true
```

The command names the project, because a plain `dotnet test` on the solution would also start the integration tests of [2.8](#28-integration-tests), which need the running image.

`TreatNoTestsAsError` makes the run fail if no test is found, because a run without tests proves nothing. Check the number of tests in the summary as well: a passing run with far fewer tests than expected means that tests were not discovered.

| Folder | What it tests |
|---|---|
| `Entities`, `Enums` | The `Quantity` value object and the unit and currency extensions: unit conversion, comparison and equality across units. |
| `Requests` | Every request validator, with normal, boundary and invalid values (for example names of 100 and 101 characters, tokens of 43, 44 and 45 characters). |
| `Services` | The business rules of the services: ownership checks between users, name uniqueness, the merging of personal categories into a global one, the transaction rules, and the whole token lifecycle of registration, email verification, login, refresh, logout and password reset. |
| `Web` | The mapping of service errors to HTTP status codes in `BaseController`, and that `ExceptionHandlingMiddleware` hides exception details outside Development. |

The services are tested without a database. `Fakes/` holds in-memory repositories that evaluate the same predicates as the real ones, and a transaction manager that records whether a service began, saved and committed a transaction. Validators, the password hasher and the token handling are the real implementations; only the email client is mocked. These tests therefore do not cover the database itself: the EF Core mapping, the unique indexes, the delete behaviours and the SQL translation of the queries are left to the integration tests ([2.8](#28-integration-tests)).

### 2.8 Integration tests

The integration tests are in the `PocketAdvisor.IntegrationTests` project and use NUnit. They test the API the way it is delivered: the image built from `Backend/Dockerfile`, started through `docker-compose.yml` with its PostgreSQL database, and called over HTTP from outside the container. In CI they run on exactly the image the `build` job made ([5.2](#52-build-once-scan-the-same-artifact)).

They cover what the unit tests cannot: the migrations and the EF Core mapping, the unique indexes, the delete behaviours and the SQL translation of the queries, together with the HTTP side: routing, model binding, the JWT authentication and the role checks, the status codes and problem details, the refresh token cookie and its rotation, and the rate limiter.

The containers run with the override `.github/integration-tests/compose.yml`, which changes only settings of the API, never the image:

- **Secrets:** a throwaway SecureStore with test values (`.github/integration-tests/create-test-secure-store.cs`), so neither `secrets.key` nor any real secret is needed.
- **Emails:** the optional `Resend:ApiUrl` setting points the Resend client at a stub (`.github/integration-tests/resend_stub.py`, Python standard library only) that records the emails instead of sending them. The tests read the verification and password reset links from it, so registration, email verification and password reset run exactly as a user goes through them. Without the setting, the API calls the real Resend API as before.
- **Exchange rates:** `ExchangeRates:ApiUrl` points the background worker at a second stub (`.github/integration-tests/exchange_rate_stub.py`, Python standard library only) instead of the Frankfurter API. It serves the same fixed euro rates for every weekday (1 EUR = 400 HUF, 1.25 USD and 0.8 GBP), so the run does not depend on the network and the stored rates are known in advance. Only the API calls it, so it publishes no host port.
- **Rate limit:** every request of a test run comes from the same address, so the run would share the limit of 5 requests per minute of the authentication endpoints. The override sets the limit and the window from `POCKETADVISOR_TEST_AUTH_PERMIT_LIMIT` and `POCKETADVISOR_TEST_RATE_LIMIT_WINDOW_SECONDS`, which the tests read as well. `RateLimitingTests` uses up that limit, checks the 429 response, and waits until the limit is lifted, so the other tests are not affected. The per-address partitioning itself cannot be tested from one address.
- **Environment:** `ASPNETCORE_ENVIRONMENT=Production`, so the tests also check that there is no seed data, no Swagger and no exception detail.

The tests use the database directly only where the API offers no way: to make a user an administrator, and to check what was stored, such as the password hash or the rows a delete should have removed.

| Folder | What it contains |
|---|---|
| `Api` | One fixture per area: `ApplicationTests` (health, Swagger hidden, every migration applied, no model change without a migration, no seed data, the exchange rates stored by the background worker), `MetricsTests` (the requests counted by route template and status code with no identifier in a label, the metrics of the worker, `/metrics` only on the metrics port and nothing else there), `UserTests` (registration, email verification, password reset), `SessionTests` (login, the JWT, forged and altered tokens, the refresh token cookie, rotation and logout), `RateLimitingTests`, `AccountTests`, `CategoryTests` (including the merge of personal categories into a new global one), `ItemTests` and `TransactionTests`. Every area also checks that a user cannot see or change the data of another user. |
| `Infrastructure` | The settings, the routes, the HTTP assertions, the client of the email stub, the exchange rates of the exchange rate stub with the wait for the worker to store them, the database access and the shared test steps. |

**Running them locally.** Stop the stack of [2.5](#25-run-the-backend-in-docker-alternative-to-24) first, because the test stack uses the same host ports, or set `POSTGRES_PORT`, `API_PORT`, `API_METRICS_PORT` and `RESEND_STUB_PORT` (and the matching `POCKETADVISOR_TEST_*` URLs and port) to free ones. The separate project name keeps the test database apart from your development data. Run the commands from the root of the repository. The variables only last for the current terminal session, so set them again in a new one.

Bash (Linux, macOS, WSL):

```bash
export COMPOSE_PROJECT_NAME=pocketadvisor-tests
export COMPOSE_FILE=docker-compose.yml:.github/integration-tests/compose.yml
export POSTGRES_DB=PocketAdvisor POSTGRES_USER=pocketadvisor_test POSTGRES_PASSWORD=local-throwaway
export ASPNETCORE_ENVIRONMENT=Production
export POCKETADVISOR_TEST_AUTH_PERMIT_LIMIT=500 POCKETADVISOR_TEST_RATE_LIMIT_WINDOW_SECONDS=10
export POCKETADVISOR_TEST_DB_USERNAME="$POSTGRES_USER" POCKETADVISOR_TEST_DB_PASSWORD="$POSTGRES_PASSWORD"
export POCKETADVISOR_TEST_SECURE_STORE="$PWD/.test-secrets/secrets.bin" POCKETADVISOR_TEST_SECURE_KEY="$PWD/.test-secrets/secrets.key"

mkdir -p .test-secrets
dotnet run .github/integration-tests/create-test-secure-store.cs -- "$POCKETADVISOR_TEST_SECURE_STORE" "$POCKETADVISOR_TEST_SECURE_KEY"
docker compose up -d --build --wait api

cd Backend
dotnet test PocketAdvisor.IntegrationTests/PocketAdvisor.IntegrationTests.csproj -c Release -- RunConfiguration.TreatNoTestsAsError=true
cd ..
docker compose down -v
```

PowerShell 7 or later (Windows):

```powershell
$env:COMPOSE_PROJECT_NAME = "pocketadvisor-tests"
$env:COMPOSE_FILE = "docker-compose.yml;.github/integration-tests/compose.yml"
$env:POSTGRES_DB = "PocketAdvisor"
$env:POSTGRES_USER = "pocketadvisor_test"
$env:POSTGRES_PASSWORD = "local-throwaway"
$env:ASPNETCORE_ENVIRONMENT = "Production"
$env:POCKETADVISOR_TEST_AUTH_PERMIT_LIMIT = "500"
$env:POCKETADVISOR_TEST_RATE_LIMIT_WINDOW_SECONDS = "10"
$env:POCKETADVISOR_TEST_DB_USERNAME = $env:POSTGRES_USER
$env:POCKETADVISOR_TEST_DB_PASSWORD = $env:POSTGRES_PASSWORD
$env:POCKETADVISOR_TEST_SECURE_STORE = Join-Path $PWD ".test-secrets\secrets.bin"
$env:POCKETADVISOR_TEST_SECURE_KEY = Join-Path $PWD ".test-secrets\secrets.key"

New-Item -ItemType Directory -Force -Path .test-secrets | Out-Null
dotnet run .github/integration-tests/create-test-secure-store.cs -- $env:POCKETADVISOR_TEST_SECURE_STORE $env:POCKETADVISOR_TEST_SECURE_KEY
docker compose up -d --build --wait api

Push-Location Backend
dotnet test PocketAdvisor.IntegrationTests/PocketAdvisor.IntegrationTests.csproj -c Release -- RunConfiguration.TreatNoTestsAsError=true
Pop-Location
docker compose down -v
```

The commands are written for PowerShell 7 (`pwsh`), not for the older Windows PowerShell 5.1. After the run, `Remove-Item Env:COMPOSE_FILE, Env:COMPOSE_PROJECT_NAME` (or `unset COMPOSE_FILE COMPOSE_PROJECT_NAME` in Bash) makes `docker compose` use only `docker-compose.yml` again in the same session.

`.test-secrets/` holds only throwaway values and is ignored by Git. The API, its metrics port, the stub and the database are reached at their defaults `http://127.0.0.1:5078/`, `http://127.0.0.1:9464/`, `http://127.0.0.1:8025/` and `127.0.0.1:5432`; `POCKETADVISOR_TEST_API_URL`, `POCKETADVISOR_TEST_METRICS_URL`, `POCKETADVISOR_TEST_EMAIL_STUB_URL`, `POCKETADVISOR_TEST_DB_HOST`, `POCKETADVISOR_TEST_DB_PORT` and `POCKETADVISOR_TEST_DB_NAME` override them. If a required variable is missing or the stack is not running, the tests fail with the reason; none is skipped, because a skipped test has not checked anything.

---

## 3. Frontend

All commands below should be run from the `Frontend/` directory.

### 3.1 Installation dependencies

```bash
npm install
```

### 3.2 Run the development server

```bash
npm start
```

The app is served at `http://localhost:4200` and calls the backend at `http://localhost:5078/api`.

The API base URL is not compiled into the bundle: `index.html` loads `config.js` before the application, and that file sets it. The development server serves `src/runtime-config/config.js`, which targets the local backend (`http://localhost:5078/api`), edit it to use another backend. A production build (`npm run build`) contains no `config.js` and no fallback URL, so the server that hosts it has to provide `config.js`, as the frontend container does ([3.3](#33-run-the-frontend-in-docker-alternative-to-32)). This way the same build runs in every environment.

### 3.3 Run the frontend in Docker (alternative to 3.2)

The frontend can also run as a container. The image is built from `Frontend/Dockerfile` in two stages: Node.js installs the locked dependencies (`npm ci`) and builds the bundle with the selected Angular configuration, then only the static files are copied into an unprivileged nginx image, so neither Node.js nor the source code or `node_modules` end up in the runtime image.

Stop `npm start` first, because both use host port `4200`. Then, from the root of the repository, start the whole stack (database, API and frontend):

```bash
docker compose up -d --build --wait
docker compose ps
curl -i http://localhost:4200/health
```

The app is then available at `http://localhost:4200`. The frontend container does not depend on the API container: nginx only serves static files, and it is the browser that calls the API. `docker compose up -d --build --wait web` therefore starts the frontend alone, next to a backend started with `dotnet run`.

The following variables in `.env` affect the frontend container (all optional):

| Variable | Default | Purpose |
|---|---|---|
| `WEB_PORT` | `4200` | Host port of the frontend, published on `127.0.0.1` only (the container listens on `8080`). It must match `Frontend:BaseUrl` of the backend, otherwise CORS rejects the API calls. |
| `ANGULAR_CONFIGURATION` | `production` | The Angular build configuration. It only selects optimisation and source maps (`.env.example` sets `development` for readable code in the browser), not the API URL. Changing it requires a rebuild (`--build`). |

The API URL is configuration of the container, not of the image: `docker-compose.yml` sets the `API_URL` environment variable of the `web` service to `http://localhost:${API_PORT}/api`. When the container starts, `nginx/40-pocketadvisor-runtime-config.sh` writes it into `config.js`, which the app loads before the bundle, and into the `connect-src` of the Content-Security-Policy, so the policy always allows exactly the API the app calls. A missing or malformed `API_URL` (it must be an absolute `http(s)` URL without a trailing slash) stops the container with an error in its log. Changing it only needs a restart (`docker compose up -d web`), not a rebuild, and the image CI publishes runs unchanged in every environment.

The API only accepts calls from the configured frontend origin (`Frontend:BaseUrl`), which is `http://localhost:4200` in `appsettings.Development.json`. The containerized frontend therefore works against a backend running in the `Development` environment, as set in `.env.example`.

> **Open the app at `http://localhost:4200`, not at `http://127.0.0.1:4200`.** The browser treats the two addresses as different origins, so CORS rejects every API call from `127.0.0.1` and the login fails with a CORS error in the browser console. The port link of the container in Docker Desktop opens `127.0.0.1`, because the port is published on the loopback interface only.

nginx serves every unknown path with `index.html`, so reloading a deep link such as `/accounts` still loads the app, while a missing `.js` or `.css` file is a real `404`. `index.html` is revalidated on every request and the hashed bundle files are cached for a year, so a new image is picked up on the next page load. Every response carries security headers, including a Content-Security-Policy that only allows scripts from the app itself and jsDelivr (Chart.js), and network calls only to the app and the API.

### 3.4 Static checks

Run these from the `Frontend/` directory. The CI pipeline ([section 5](#5-continuous-integration)) runs the same commands, so a change that passes them locally also passes its frontend static-check job.

```bash
npm ci
npm run format:check
npm run lint
npm run audit:prod
```

`npm run format:check` runs Prettier in check mode, and `npm run format` fixes the findings. `npm run lint` runs ESLint through `ng lint` with the ESLint, typescript-eslint and angular-eslint recommended rules, including the template and accessibility rules for the HTML templates (`eslint.config.mjs`). `npm run audit:prod` fails on any known high or critical vulnerability in the production dependencies, the code that is shipped to the browser. Development tooling is left out of this gate, but a plain `npm audit` lists its findings as well.

After adding, removing or updating a package, commit the updated `package-lock.json` together with `package.json`, because `npm ci` installs exactly the locked versions and fails if the two files disagree.

### 3.5 Unit tests

The unit tests are the `*.spec.ts` files next to the code they test. They run with [Vitest](https://vitest.dev) through Angular's `ng test` builder, in Node.js with `jsdom` instead of a real browser. They need neither the backend nor the database. Run them from the `Frontend/` directory:

```bash
npm test -- --watch=false
```

Without `--watch=false` the tests run again on every change. The CI pipeline ([section 5](#5-continuous-integration)) runs `npm run test:ci`, which runs the same tests and also writes a JUnit report to `TestResults/unit-tests.xml`. `ng test` fails if it finds no spec file, because a run without tests proves nothing. Check the number of tests in the summary as well: a passing run with far fewer tests than expected means that tests were not discovered.

| Folder | What it tests |
|---|---|
| `core/services` | Every API service sends the right method, URL, body and query parameters. `SessionService`: login, logout and the refresh of the session, including that concurrent callers share a single refresh request, because the refresh token can only be used once. `ApiErrorService`: the mapping of the backend validation errors onto the form fields, including indexed paths such as `Items[1].TotalPrice`. |
| `core/interceptors` | The JWT is added to every request except the session endpoints. On 401 the session is refreshed once and the request is retried. If the refresh fails, the session ends and the login page opens. |
| `core/guards` | The redirects of `authGuard`, `noAuthGuard` and `adminGuard`, with the real `SessionService`, including a JWT that cannot be decoded. |
| `core/utils` | Reading the JWT payload: base64url with `-` and `_`, missing padding, UTF-8 claims and malformed tokens, and every supported form of the role claim. |
| `core/enums` | Every unit has a unique label and lies in the number range of a unit category, which the transaction dialog relies on. |
| Components | For the pages and the dialogs: what they load and show, what they send to the services, how they handle backend errors, which dialog result reloads a list, and the calculations of the transaction and item pages (amounts, totals, units per item, the chart data per day). |

The tests replace the services of a component with test doubles (`vi.fn()`). The service tests use Angular's `HttpTestingController` instead of a server. Shared helpers are in `src/testing/`. Neither the spec files nor the helpers are part of the production build (`tsconfig.app.json`) or of the Docker build context (`.dockerignore`). These are unit tests, so they do not check the real backend contract or the behaviour in a real browser. Those are left to the integration and end-to-end tests.

---

## 4. Dockerfile linting

Both Dockerfiles are checked with [hadolint](https://github.com/hadolint/hadolint), which lints the Dockerfile instructions and, through ShellCheck, the shell commands in the `RUN` steps. Run it from the root of the repository, because hadolint reads its configuration (`.hadolint.yaml`) from the directory it is started in. The CI pipeline ([section 5](#5-continuous-integration)) runs the same command, so a change that passes it locally also passes its Dockerfile lint job.

```bash
docker run --rm -v "${PWD}:/repo:ro" -w /repo hadolint/hadolint:v2.14.0@sha256:27086352fd5e1907ea2b934eb1023f217c5ae087992eb59fde121dce9c9ff21e /bin/hadolint Backend/Dockerfile Frontend/Dockerfile
```

The command works the same in Bash and PowerShell. The repository is mounted read-only. The image is pinned by its digest as well as its tag: a tag can be moved to different content, but the digest always refers to the same image, so everyone runs exactly the same hadolint build and rules. To update hadolint, change both the tag and the digest. A standalone binary of the same version from the [releases page](https://github.com/hadolint/hadolint/releases/tag/v2.14.0) works too: `hadolint Backend/Dockerfile Frontend/Dockerfile`.

`.hadolint.yaml` sets the following rules on top of the built-in ones:

- `failure-threshold: style` makes the run fail on every finding, down to the style level, in the same way that the backend treats every warning as an error.
- `trustedRegistries` only allows base images from `mcr.microsoft.com` and Docker Hub.
- `label-schema` with `strict-labels` requires every final image to have the `org.opencontainers.image.title`, `version` and `source` labels, and rejects any other label.

If a finding has to be accepted rather than fixed, put an inline `# hadolint ignore=<rule>` on the line before the instruction, together with a comment that gives the reason. Do not turn the rule off for the whole repository in `.hadolint.yaml`.

---

## 5. Continuous integration

The pipeline is defined in `.github/workflows/ci.yml`. It runs for every pull request to `main` or `dev` and for every push to `main` or `dev`. `main` is the release branch and `dev` is the working branch. While a pull request from `dev` to `main` is open, a push to `dev` starts two runs on purpose: one checks the head of `dev`, the other the merge of `dev` into `main`. Every job only gets read access to the repository, except `publish` ([5.7](#57-publishing-and-attestations), `main` only), and no job uses repository secrets. The release workflow ([7.4](#74-releases-promotion-and-rollback)) also starts the pipeline by hand (`workflow_dispatch`) on the branch of each release pull request it opens, because a pull request opened with a workflow's own token starts no run, and its required checks would never report. Every action is pinned to a full commit SHA, with the version in a comment, and the checkout does not keep the token in the local Git configuration. Every job has a time limit, so a stuck step fails instead of running indefinitely. A new push to a pull request or to `dev` cancels the older run of the same pull request or branch, but runs on `main` are never cancelled, so every commit on `main` gets a full result.

The two badges at the top of this README show the result of the latest run for a push to `main` and to `dev`, with the branch name in the label. GitHub's own badge always shows the workflow name and cannot be labelled, so the badges are rendered by [shields.io](https://shields.io), which reads the status of the same runs. They only count push runs: a pull request run is about the merge of the pull request, not about the branch itself, and GitHub would otherwise also count the run of a pull request from `dev` under `dev`.

### 5.1 Jobs

```
backend-static      ─┐
backend-unit-tests  ─┤           ┌─ image-scan (pocketadvisor-api, pocketadvisor-web)
frontend-static     ─┤           │
frontend-unit-tests ─┤           ├─ integration-tests (load ─ start ─ smoke test ─ full suite)
dockerfile-lint     ─┼─ build ───┤
secret-scan         ─┤           ├─ kind-deploy (dev + staging ─ load tests ─ release and rollback under load ─ database loss ─ backup and restore)
chart-lint          ─┤           │
gate-tests          ─┤           └─ argocd (Argo CD syncs dev + staging from this commit ─ smoke test ─ self-heal)
observability-config─┤
opentofu-static     ─┘

opentofu-static ─── opentofu (cluster ─ platform ─ root Application ─ second plan: no changes ─ drift)
```

| Job | What it checks | Local equivalent |
|---|---|---|
| `backend-static` | Locked restore with the NuGet vulnerability audit, code style, and the build with the .NET analyzers. Every warning is an error. | [2.6](#26-static-checks) |
| `backend-unit-tests` | The business rules of the backend without a database: the request validators, the services, the error mapping of the controllers and the exception middleware. A run that finds no tests fails. | [2.7](#27-unit-tests) |
| `frontend-static` | Locked install, Prettier, ESLint and the audit of the production dependencies, on the Node.js version of `Frontend/.nvmrc`, which is the major version of `Frontend/Dockerfile`. | [3.4](#34-static-checks) |
| `frontend-unit-tests` | The services, the session interceptor, the route guards and the logic of the components, without a backend or a browser. A run that finds no tests fails. | [3.5](#35-unit-tests) |
| `dockerfile-lint` | Both Dockerfiles with the pinned hadolint image and `.hadolint.yaml`. | [4](#4-dockerfile-linting) |
| `secret-scan` | The checked-out files and the whole Git history for committed secrets, and a negative control with a key that was committed and deleted again ([5.4](#54-secret-scan)). | `trivy fs --scanners secret --exit-code 1 .` and `bash .github/scripts/scan-history-secrets.sh` |
| `chart-lint` | The Helm chart with the values of every environment: `helm lint` (including `values.schema.json`), the rendered manifests strictly against the Kubernetes 1.37 API schemas (kubeconform), negative controls that the schema must reject, and a Trivy misconfiguration scan of the chart. | [6.6](#66-checks) |
| `gate-tests` | The security gate and the observability consistency check themselves, with synthetic inputs ([5.3](#53-image-scan-and-security-gate), [8.4](#84-checks)). | `python3 -m unittest discover -s .github/scripts -p 'test_*.py'` |
| `observability-config` | The Prometheus configuration, the SLI recording rules and alerts against synthetic series (`promtool test rules`), the Loki and Alloy configuration, all with the images of `docker-compose.yml`, and that the dashboards only query existing recording rules and link to existing runbooks. | [8.4](#84-checks) |
| `opentofu-static` | Both OpenTofu stacks: `tofu fmt -check`, `tofu validate` with exactly the providers of the committed lock files, and a Trivy misconfiguration scan. | [9.7](#97-evidence-in-ci) |
| `build` | Builds each image once, with the production Angular configuration, and saves it with checksums ([5.2](#52-build-once-scan-the-same-artifact)). | |
| `image-scan` | Inventory, vulnerability scan and security gate of the built archives, once per image. | |
| `kind-deploy` | Loads both built archives (after the same identity checks) into a Kind cluster created from `deploy/kind/cluster.yaml`, deploys them into the `dev` and `staging` environments with the scripts of section 6, and checks both from the runner through the port mappings, as a browser would. It measures a baseline load test against `dev`, then switches `dev` to another version and rolls it back while the load test runs, deletes the database pod under load and checks that the same baseline passes again, replaces the database pod and checks that the data is still there, and replaces the API pod. It takes a backup of `dev`, deletes the database volume, and restores the backup ([10](#10-reliability-and-recovery)). Last, it rotates the token secrets of `dev` and checks that a token from before the rotation is rejected and a new login is accepted ([5.9](#59-secret-management-and-rotation)). | [6](#6-kubernetes-kind-and-helm), [10](#10-reliability-and-recovery) |
| `argocd` | Loads the same archives into a second Kind cluster, installs the pinned Argo CD release and the Secrets of both environments with the platform stack of OpenTofu (without the root Application), and creates the project and the Applications of `deploy/argocd/apps` with two changes: Argo CD renders this commit instead of `main`, and the built images replace the published ones (`deploy/kind/local-images.values.yaml`). It waits until both environments are Synced and Healthy at this commit and the PostSync smoke test passed, checks them from the runner, then scales a Deployment and deletes a Service by hand and checks that Argo CD reverts both. Last, a new plan of the platform stack must find nothing to change. | [7](#7-continuous-delivery-with-argo-cd-gitops) |
| `opentofu` | Provisions the local platform from scratch with OpenTofu, as on a developer machine: rejects an untranslated `cluster.yaml` field (negative control), creates the cluster from a saved plan and compares it with `cluster.yaml`, applies the platform with the root Application and waits until it is Synced and Healthy, checks that a second plan of each stack finds no changes, and deletes a Secret by hand to check that the next plan finds exactly that drift and its apply corrects it. It needs no image, so it runs next to the build. | [9](#9-infrastructure-as-code-opentofu) |
| `integration-tests` | Loads the built API archive and checks that it is the recorded image, starts it with its database, the Resend stub and the exchange rate stub through `docker-compose.yml` and the test override, and waits until all of them report healthy, together with the observability stack of section 8. A smoke test then checks that the running container is that image and answers `GET /health` from outside. Only if it passes does the full integration suite run against it over HTTP. A run that finds no tests fails. Afterwards it checks the telemetry of the run: Prometheus scrapes the API and every rule evaluates, the SLIs have values, Loki has the request log, and Grafana provisioned the dashboards. | [2.8](#28-integration-tests), [8](#8-observability) |

The first ten jobs check the source and run in parallel. The build only starts when all of them have passed, and the scan, the integration tests, the Kind deployment and the Argo CD sync only start when the build has passed. The OpenTofu provisioning only needs the OpenTofu checks, so it runs next to the build. Inside the integration test job, the smoke test runs first, so a broken image fails within seconds instead of after the whole suite. A job that was skipped because an earlier job failed has not checked anything, so a skipped job is not a passed one.

Besides the pipeline, the `security-rescan` workflow ([5.8](#58-scheduled-re-scan-of-the-running-releases)) checks the releases that `dev` and `staging` run against the current vulnerability database every day.

The test jobs keep their results for 14 days, also when the job fails, so a failing test can be read without running the pipeline again: `backend-unit-test-results-<commit>-<attempt>`, `frontend-unit-test-results-<commit>-<attempt>`, and `integration-test-results-<commit>-<attempt>`, which also holds the logs of the database, stub, API and observability containers.

A green run means that the source passed the static checks, that the unit tests passed, that the images could be built, that the security gate passed for the built images, that the built API image passed the integration tests from its HTTP API down to PostgreSQL, that both images can be deployed with the Helm chart, upgraded and rolled back, that Argo CD can reconcile both environments from the commit and keeps them in that state, and that the local platform can be provisioned from scratch with OpenTofu, converges (a second plan finds nothing to change) and corrects drift. The integration tests do not cover the frontend together with the backend, nor the delivery of real emails: CI has no Resend key, so the emails go to the stub, and the exchange rates come from a stub instead of the Frankfurter API.

### 5.2 Build once, scan the same artifact

The `build` job builds the API and the web image once, with the commit SHA as `APP_VERSION`. For a pull request this commit is the merge of the pull request into its target branch that GitHub creates for the run, so the merged state is what gets checked. `build-info.json` records it together with the head commit of the pull request.

Both images are saved with `docker image save` and uploaded as the `candidate-images-<commit>` artifact for 7 days, together with:

- `SHA256SUMS`, the SHA-256 of each archive,
- `build-info.json`, with the commit, the pull request head, the ref, the event, the run, the tags and the image ID of each image.

The `image-scan` job downloads this artifact instead of building again. It checks the archives against `SHA256SUMS`, reads the image ID from the archive itself (`.github/scripts/image-config-digest.sh`, which also hashes the image configuration again), and stops if it differs from the ID that the `build` job reported as a job output. The archive checksum is compared with the output the same way. `SHA256SUMS` and `build-info.json` travel inside the artifact, so they only detect corruption. The job outputs travel through the workflow itself, so an artifact whose archives, checksums and build information were all replaced is still rejected. The security gate then checks that the report is about that same image ID. A rebuild could produce a different image, so the scan and the integration tests have to look at exactly these archives. The `integration-tests` job checks the API archive the same way before it loads it. After loading, it checks that the tag holds the content of the archive (the same layers as the archived image configuration), because Docker reports the ID of a loaded image in a format that depends on its image store: the configuration digest in the classic store, the manifest digest in the containerd store. The smoke test then checks that the running container uses exactly that loaded image.

An artifact name must be unique within a workflow run, and the artifacts of every attempt belong to the same run. The artifacts that later jobs download (`candidate-images-<commit>` and `security-reports-<image>-<commit>`) therefore have no attempt number in their names, and their uploads use `overwrite: true`: with "Re-run failed jobs" a re-run job still finds the artifact of the attempt in which its predecessor succeeded, and a re-run of the producing job replaces the older artifact. The checks against the `build` job outputs still decide which archive is accepted, because a re-run of `build` also re-runs every job after it. The test results are only read by people, so their names keep the attempt number, and the results of each attempt are kept.

The base images of both Dockerfiles are pinned by tag and digest (`tag@sha256:...`, the digest of the multi-platform index), so a moved tag cannot change what the build starts from. The runtime images still upgrade the OS packages of the base image, so two builds of the same commit on different days can differ in those packages. The security gate and the image ID of each run show exactly what was built. To update a base image, change the tag and the digest together (`docker buildx imagetools inspect <image>:<tag>` prints the digest), or merge the Dependabot pull request that does it.

The identifiers refer to different things and are not expected to be equal: the commit SHA identifies the source, the tag is a movable name, the image ID is the digest of the image configuration, and the archive checksum covers the bytes of one `.tar` file. The checksum shows that the archive did not change between the jobs of the run; it does not prove who made it.

### 5.3 Image scan and security gate

The scanner is [Trivy](https://trivy.dev), pinned to one version in `.github/scripts/install-trivy.sh`. The script only installs the downloaded release if its SHA-256 matches the digest stored in the script. To update Trivy, change the version and the digest in the same commit.

For each image the job produces these files, uploaded as the `security-reports-<image>-<commit>` artifact for 14 days, also when the job fails:

| File | Content |
|---|---|
| `sbom.cdx.json` | The inventory (SBOM) of the image in CycloneDX format. |
| `findings.json` | The vulnerability report. Trivy only collects the findings here; it does not decide. |
| `scanner.json` | The Trivy version and the timestamps of the vulnerability database it used. |
| `scan-context.json` | The image, its image ID, the archive checksum, the commit, the run and the scan time. |
| `policy.json` | A copy of the policy the decision was made with. |
| `decision.json` | The decision of the gate, with the blocking and accepted findings. |

The decision is made by `.github/scripts/security_gate.py`, which applies `.github/security-policy.json`. The decision also appears in the summary of the workflow run.

| Decision | Exit code | Meaning | What to do |
|---|---|---|---|
| PASS | 0 | The report is complete, and no finding blocks under the policy. | Nothing. |
| BLOCK | 1 | The report is complete, and at least one finding blocks. | Fix it (usually by updating the base image or a package), or record a justified exception. |
| ERROR | 2 | No trustworthy decision is possible: the report is missing, incomplete or about another image, the vulnerability database is missing or older than the policy allows, or the policy or an exception is invalid or expired. | Fix the cause. An incomplete scan is never treated as a clean one. |

The current policy:

- **CRITICAL** and **HIGH** findings block, including findings for which no fixed version exists yet: a missing fix does not make the finding harmless. MEDIUM, LOW and UNKNOWN findings are listed in the reports but do not block.
- The vulnerability database may be at most 24 hours old.

If a blocking finding cannot be fixed right away, it can be accepted with an exception in `.github/security-policy.json`. An exception covers exactly one vulnerability of one package version in one image, and every field is required:

```json
{
  "artifact": "pocketadvisor-api",
  "vulnerability_id": "CVE-2026-12345",
  "package": "libexample",
  "installed_version": "1.2.3-1",
  "reason": "Why the risk is acceptable for now.",
  "evidence": "The fact this is based on, e.g. the affected function is never called (link to the code or issue).",
  "owner": "Who follows it up",
  "approved_by": "Who accepted the risk",
  "expires_at": "2027-01-31T23:59:59+01:00",
  "review_condition": "When to look at it again, e.g. when the base image ships a fixed version."
}
```

- There are no wildcards. A different package version, for example after a base image update, is a new finding that needs its own decision.
- `expires_at` must have a UTC offset. The exception is valid until that moment; from that moment on, the gate reports an ERROR until the exception is renewed after a new review, or removed.
- An exception that no longer matches any finding is reported as a warning, so it can be removed.
- Add an exception in its own pull request, so the decision is reviewed and stays visible in the history. The finding is not hidden: it stays in the reports and the summary as accepted.

The `gate-tests` job tests the gate logic with synthetic reports: a clean report passes, a blocking finding blocks, and an expired exception, a missing database, a report about another image and a malformed report all end in ERROR. These tests show that the gate reacts correctly to known inputs; they say nothing about the vulnerabilities of the real images, which only the live scan can show.

### 5.4 Secret scan

The `secret-scan` job runs the Trivy secret scanner twice, with the same pinned release and the same rules, and fails if either run finds a secret such as an API key or a private key. Trivy masks the matched values, so the log does not repeat them.

1. **The files of the checked-out commit**: `trivy fs --scanners secret --exit-code 1 .`
2. **The whole Git history**: `bash .github/scripts/scan-history-secrets.sh`. A secret that was committed and deleted in the next commit is not in the files of the last commit, but it is in every clone, so the first scan cannot see it. The script writes every distinct file version that any commit of any fetched branch ever contained into a temporary directory, under its original path (so the path rules of Trivy apply as in the first scan), scans that directory, and removes it. A finding is reported with the rule, the file, the line and the first commit that has it, never with the value. The checkout of the job has `fetch-depth: 0`, because a shallow clone would hide most of the history.

The history scan has the same three outcomes as the security gate ([5.3](#53-image-scan-and-security-gate)): exit code 0 (scanned completely, nothing found), 1 (a secret was found) and 2 (no trustworthy result: a shallow clone, a missing tool, a failed Trivy run or an unreadable report). A scan that did not run is never a clean one.

The step after it, `.github/scripts/test-history-scan.sh`, is the negative control. In a throwaway repository it checks that a clean history passes, that a private key (generated with OpenSSL, never stored in this repository) that is committed and deleted in the next commit is invisible to the first scan but found by the history scan, that the report names the file without repeating the key, and that a shallow clone ends in exit code 2.

What the scans do not show:

- Trivy recognises known formats (private keys, cloud and service tokens), not any password. A value without a recognisable shape is not found.
- Files larger than 1 MiB are counted and reported, not scanned. Only the branches that the job fetched are covered, not forks, deleted branches or objects that no ref reaches. GitHub's own secret scanning and push protection (repository settings, not part of this repository) are a useful complement.
- The encrypted `secrets.bin` is a binary file and not a finding; what protects it is `secrets.key`, which must never be committed. If the key is ever exposed, see [5.9](#59-secret-management-and-rotation).

If a real secret is ever found, first revoke or rotate it at the service that issued it, then remove it from the repository. Deleting it in a new commit, or even rewriting the history, does not invalidate a secret that was already pushed.

### 5.5 Dependency updates

`.github/dependabot.yml` makes Dependabot check every day at 06:00 (Budapest time) and open a pull request for new versions of the pinned GitHub Actions, the NuGet and npm packages, the base images of the two Dockerfiles and the database image in `docker-compose.yml`. Related packages are grouped, for example Angular together with angular-eslint. Dependabot reads this file from the default branch (`main`), so it only takes effect once the file is on `main`. Its pull requests target `dev`, the working branch, so the updates reach `main` together with the rest of the work. These pull requests go through the same pipeline and review as any other change.

### 5.6 Required checks

The workflow reports the results, but by itself it does not stop a pull request from being merged. The checks are made mandatory by a ruleset in the repository settings on GitHub, which applies to both `main` and `dev`. The ruleset requires a pull request for every change to these branches, and it only allows the merge once the following status checks have passed: `Backend static checks`, `Backend unit tests`, `Frontend static checks`, `Frontend unit tests`, `Dockerfile lint`, `Secret scan`, `Helm chart checks`, `Security gate unit tests`, `Build images`, `Image scan (pocketadvisor-api)`, `Image scan (pocketadvisor-web)`, `Integration tests`, `Kind deployment`, `Argo CD sync`, `OpenTofu checks` and `OpenTofu provisioning`.

### 5.7 Publishing and attestations

The `publish` job runs only for a push to `main`, and only after the image scan, the security gate, the integration tests and the Kind deployment have passed. For each image it repeats the checks of [5.2](#52-build-once-scan-the-same-artifact) (the archive checksum and the image ID against the `build` job's outputs, and that the SBOM and the scan are about this image ID), loads the archive, checks that the loaded layers are the archive's layers, and pushes it to GitHub Container Registry as `ghcr.io/<owner>/<repository>/<image>:<commit>`. So what is published is exactly what was built, scanned and tested, not a rebuild.

Two signed statements are then attached to the pushed digest, using the run's OIDC identity, so there is no stored key or secret:

- the **build provenance** (which workflow, which commit and which run made this digest),
- the **SBOM** (`sbom.cdx.json`, the inventory that the image scan made from the same archive).

`publish` is the only job with more than read access (`packages: write`, `id-token: write`, `attestations: write`), the others keep `contents: read`. A tag can be moved, so use the digest. To check a published image (needs the GitHub CLI):

```bash
gh attestation verify oci://ghcr.io/<owner>/<repository>/pocketadvisor-api@sha256:<digest> --owner <owner>
gh attestation verify oci://ghcr.io/<owner>/<repository>/pocketadvisor-api@sha256:<digest> --owner <owner> --predicate-type https://cyclonedx.org/bom
```

The attestation shows where the digest came from. It does not show that the image is free of vulnerabilities: that is what the security gate decided for this digest's content.

Publishing does not deploy anything. The release workflow takes the published digests from here, verifies these attestations and proposes the release for `dev` in a pull request ([7.4](#74-releases-promotion-and-rollback)).

### 5.8 Scheduled re-scan of the running releases

The security gate decides once, when an image is built. A vulnerability published a week later does not change that verdict, although the image keeps running. The `security-rescan` workflow (`.github/workflows/security-rescan.yml`) asks the same question again every day at 03:41 UTC, and on demand (Actions, "Run workflow"), for what the environments run according to Git:

1. It reads the repository, the digest and the release commit of each image from `deploy/environments/dev/values.yaml` and `deploy/environments/staging/values.yaml`. An environment without a release is an error, not a pass: nothing was checked.
2. It verifies the signed build provenance of the digest: built by `ci.yml` of this repository, from that commit of `main`, on a GitHub-hosted runner (the check of the release workflow, [7.4](#74-releases-promotion-and-rollback)).
3. It pulls the image by digest, saves it as an archive and identifies it from the archive, as the image scan does ([5.2](#52-build-once-scan-the-same-artifact)).
4. It makes a new inventory (CycloneDX SBOM) and a vulnerability report with the pinned Trivy, and applies the same gate and the same `.github/security-policy.json`, including its exceptions and the 24 hour limit for the age of the vulnerability database.

The reports of each run are kept for 30 days as `rescan-reports-<environment>-<image>-<run>-<attempt>`, also when the gate blocks. Because the SBOM of every scanned release is kept, a new advisory can be traced to the releases that contained the component.

A BLOCK or an ERROR fails the run, and GitHub notifies the people who watch the repository. The fix is a new release: update the base image or the package, let the pipeline publish it, and merge the release pull request ([7.4](#74-releases-promotion-and-rollback)). A finding that cannot be fixed yet needs a reviewed exception with an expiry, as in [5.3](#53-image-scan-and-security-gate). The workflow only reads: it deploys and changes nothing.

Limits: it checks the releases that Git describes, not what runs in someone's local cluster. A `dev` and a `staging` that run the same release are scanned twice, with the same result. A scheduled workflow only runs from the default branch, and GitHub disables it after 60 days without repository activity. It is not a required check of pull requests.

### 5.9 Secret management and rotation

| Secret | Where it lives | Who reads it |
|---|---|---|
| Database user and password | `.env` (git-ignored) for Docker Compose; the `pocketadvisor-database` Secret of each Kubernetes environment; the same values inside the SecureStore | The database container; the API, through the SecureStore |
| Four token secrets (`TokenSecrets:JsonWeb`, `Refresh`, `EmailVerification`, `PasswordReset`) | The SecureStore (`secrets.bin`) | The API |
| Resend API key | The SecureStore | The API |
| SecureStore key `secrets.key` | Git-ignored; handed over out of band; the `pocketadvisor-secure-store` Secret of each environment; a Compose secret | The API (a file mounted at runtime) |
| CI | No repository secrets. The jobs use throwaway stores and passwords, the run's own `GITHUB_TOKEN`, and the OIDC identity of the run for the attestations, so there is no stored key | |

How each stage of the life cycle is handled:

- **Create**: `secrets.bin` holds only values the application needs; the token secrets are random (`openssl rand -base64 48`). Every environment should have its own store ([6.3](#63-create-the-secrets)).
- **Hand over**: `secrets.key` goes through a secure out-of-band channel, never through Git, a chat or a CI artifact. On the cluster that OpenTofu manages, the Secrets are inputs of the platform stack and are stored only in its encrypted state ([9.4](#94-state-encryption-and-locks)); `create-secrets.sh` pipes them to `kubectl` on stdin, so no value appears on a command line or in a file. Argo CD may not manage Secrets (checked in CI, [7](#7-continuous-delivery-with-argo-cd-gitops)).
- **Use**: the images contain no secret (the `.dockerignore` of the backend excludes `secrets.bin`, `*.key` and `.env` from the build context); the store and its key are mounted at runtime, and the image scan would show a key file in a layer.
- **Rotate and revoke**: below.
- **Detect**: the secret scan of the files and of the whole history ([5.4](#54-secret-scan)).

**Rotating the token secrets** (planned, for example every year, or after a suspected exposure). Run on your own machine, in the directory of the store; the value appears on the command line of this one command, so keep it out of the shell history (`set +o history`):

```bash
SecureStore --store ./secrets.bin --keyfile ./secrets.key set "TokenSecrets:JsonWeb" "$(openssl rand -base64 48)"
```

The same for the other token secrets. The effects: a new `JsonWeb` secret invalidates every issued JWT immediately (clients refresh them with their refresh token cookie); a new `Refresh` secret makes every stored refresh token hash unmatchable, so every user has to log in again; a new `EmailVerification` or `PasswordReset` secret invalidates the links already sent. Then, for each environment: commit the changed `secrets.bin` in a pull request, replace the Secret (with a plan and apply of the platform stack on the cluster OpenTofu manages, [9.5](#95-changes); with `bash deploy/scripts/create-secrets.sh <environment>` on a cluster prepared by hand), and restart the API (`kubectl --context kind-pocketadvisor -n pocketadvisor-<environment> rollout restart deployment/pocketadvisor-api`), because a running pod does not read a changed Secret. Finish with the check of both sides: a token from before the rotation must be rejected (401) and a new login must work (200). A new token that works is not enough, because a rotation that changed nothing would pass too.

**Other secrets.** The Resend key: create a new key at Resend, put it in the store, restart the API, then revoke the old key at Resend. The database password has to change in three places that must agree: in PostgreSQL (`ALTER USER`), in the store and in the `pocketadvisor-database` Secret, so plan a short interruption.

**A leaked `secrets.key`** (or a leaked decrypted value) is an incident, not a rotation: revoke first. Every value in the store is exposed, and the committed history of `secrets.bin` stays decryptable with that key, so treat all of it as burned: create a new store with a new key and new random token secrets, revoke the Resend key at Resend, change the database password, replace the Secrets of every environment and restart the API. Cleaning the Git history is a separate step, in a shared repository it affects everyone's clones, and it does not replace the revocation.

**The rotation drill in CI.** The last step of the `kind-deploy` job (`.github/scripts/rotation-drill.sh`) runs this procedure on `dev`, with a throwaway store: it logs in and checks that the token is accepted (200), replaces the Secret with a store with new random token secrets, restarts the API, checks that the same token is now rejected (401), and checks that a new login works and its token is accepted (200). It shows that the deployment picks up a replaced Secret only after the restart and that old tokens stop working. It does not show that the real store was rotated correctly, that copies of the old key are gone, or that an upstream service (Resend, PostgreSQL) revoked the old value: those need to be checked at the service itself.

Vulnerabilities in the application are reported as described in [SECURITY.md](SECURITY.md).

## 6. Kubernetes (Kind and Helm)

Besides Docker Compose, the application can run in a local Kubernetes cluster, installed with a Helm chart. Each environment is a separate release in its own namespace, with its own database, Secrets, configuration and ports, and it pins the release it runs in Git.

This section installs the environments by hand, with `helm` through `deploy/scripts/deploy.sh`. That is what CI does on its throwaway cluster, and it is the way to try out locally built images. On a cluster where Argo CD manages the environments ([7](#7-continuous-delivery-with-argo-cd-gitops)), the environments follow `main` and `deploy.sh` refuses to touch them: there the cluster, Argo CD and the Secrets are provisioned with OpenTofu ([9](#9-infrastructure-as-code-opentofu)), and the deployment, the version switch and the rollback go through Git.

| Path | Content |
|---|---|
| `deploy/kind/cluster.yaml` | The Kind cluster: one node, with the node image pinned by digest, and the port mappings of the environments on `127.0.0.1`. |
| `deploy/charts/pocketadvisor/` | The chart: the API and web Deployments, the PostgreSQL StatefulSet with its persistent volume, the Services, a NetworkPolicy and a `helm test` smoke test. `values.yaml` holds the defaults, `values.schema.json` validates every value before rendering. |
| `deploy/environments/<name>/values.yaml` | What differs per environment: the release it runs (the published images, by commit and digest), the ASP.NET Core environment, the addresses and the ports. |
| `deploy/kind/local-images.values.yaml` | An override for `deploy.sh`: the locally built images loaded into the node, instead of the published ones the environment pins. |
| `deploy/scripts/` | `load-images.sh`, `create-secrets.sh` and `deploy.sh`, used the same way locally and in CI (and `wait-for-app.sh` of section 7). Every command names the `kind-pocketadvisor` context explicitly, so the scripts never act on another cluster. |

| Environment | Namespace | Frontend | API | Configuration |
|---|---|---|---|---|
| `dev` | `pocketadvisor-dev` | `http://localhost:4300` | `http://localhost:5300` | `Development`: Swagger and the demo data, like the Compose setup |
| `staging` | `pocketadvisor-staging` | `http://127.0.0.1:4301` | `http://127.0.0.1:5301` | `Production`: no Swagger, no demo data, two web replicas |

The ports do not overlap with Docker Compose (`4200`, `5078`, `5432`), so both can run at the same time. Staging uses `127.0.0.1` on purpose: browsers keep cookies per host name and not per port, so with different host names the refresh token cookies of the two environments do not overwrite each other. Open each environment at exactly the address in the table, otherwise CORS rejects the API calls.

### 6.1 Create the cluster

```bash
kind create cluster --config deploy/kind/cluster.yaml
kubectl --context kind-pocketadvisor get nodes
```

This is the manual way, the one CI uses for its throwaway clusters. The cluster stack of OpenTofu creates the same cluster from the same file ([9](#9-infrastructure-as-code-opentofu)), and it is the way for the cluster that Argo CD manages.

The cluster is a single node inside Docker. It shows how the deployment, the probes, the rollouts and the persistent volume behave, but three pods on one node still depend on that one machine, so it proves nothing about surviving a node failure.

### 6.2 Build and load the images

The environments pin the images that CI published to GitHub Container Registry ([5.7](#57-publishing-and-attestations)), by digest. To run images built on your machine instead, build them and load them into the node: a Kind node has its own image store, separate from Docker's. `docker compose build` tags them with `APP_VERSION` of `.env` (`1.0.0` here), and `deploy.sh` then gets the same version with the override file (6.4). With `APP_VERSION=1.0.0` in `.env`:

```bash
docker compose build api web
bash deploy/scripts/load-images.sh        # the version defaults to APP_VERSION of .env
```

`deploy/kind/local-images.values.yaml` sets `pullPolicy: Never` for these local images, so an image that was not loaded fails with `ErrImageNeverPull` instead of a pull attempt from a registry, and it clears the digests of the environment, which would otherwise win over the tag. The web image takes its API URL from the environment at start-up ([3.3](#33-run-the-frontend-in-docker-alternative-to-32)), so the same two images serve both environments.

The published images are pulled by the node itself. While the two packages on GitHub are private, the node needs a `docker-registry` Secret with a token that can read them, named in `imagePullSecrets` of the environment; once they are public (they contain no secret, the SecureStore is mounted at run time), it needs nothing.

### 6.3 Create the Secrets

The chart refers to two Secrets by name and never contains secret values. They are created per environment, out of band:

```bash
bash deploy/scripts/create-secrets.sh dev
bash deploy/scripts/create-secrets.sh staging
```

On the cluster that OpenTofu manages, the platform stack owns these two Secrets ([9.5](#95-changes)): change them there, not with this script, otherwise the next apply puts the old values back.

- `pocketadvisor-database`: the database username and password. By default they are read from `POSTGRES_USER` and `POSTGRES_PASSWORD` of `.env`, and they must match the credentials in the SecureStore.
- `pocketadvisor-secure-store`: `secrets.bin` and `secrets.key` of the backend ([2.2](#22-obtain-the-key-file-existing-store) / [2.3](#23-create-your-own-store-independent-setup-only)), or other files given in `SECURE_STORE` and `SECURE_KEY`.

For real isolation, give each environment its own store and credentials. `GENERATE_SECURE_STORE=1` creates a throwaway store with random token secrets for the given `POSTGRES_USER`/`POSTGRES_PASSWORD` (this is what CI does), but its Resend key is a placeholder, so that environment cannot send emails. The manifests are piped to `kubectl` on stdin, so the values never appear on a command line or in a temporary file. A running pod does not see a changed Secret: run `kubectl --context kind-pocketadvisor -n pocketadvisor-<env> rollout restart deployment/pocketadvisor-api` afterwards.

### 6.4 Deploy an environment

```bash
bash deploy/scripts/deploy.sh dev --values deploy/kind/local-images.values.yaml --set image.tag=1.0.0
bash deploy/scripts/deploy.sh staging --values deploy/kind/local-images.values.yaml --set image.tag=1.0.0
```

Without the two extra arguments, `deploy.sh` installs the published release that the environment's values file pins. `deploy.sh` uses the same inputs (the chart, the environment's values file and any extra arguments) for every step, so what is checked is exactly what gets installed:

1. `helm lint`, which also validates the values against `values.schema.json`,
2. a server-side dry run of the rendered manifest against the cluster's API,
3. `helm upgrade --install --wait`, which only returns once every workload is ready,
4. `helm test`, a pod that calls the API (`/health` must be `Healthy`, so the database is reachable) and the frontend through their Services, and checks that `config.js` points to this environment's API.

`helm upgrade` succeeding is not yet proof that the application works: open the frontend, or check from outside the cluster, the same path the browser takes:

```bash
curl -i http://localhost:5300/health
curl -s http://localhost:4300/config.js
kubectl --context kind-pocketadvisor -n pocketadvisor-dev get pods,svc,pvc
```

The API applies the database migrations before it starts listening, so its startup probe allows up to a minute for the first start. Its readiness probe is `/health`, which includes the database check, so an API that cannot reach the database is taken out of its Service but not restarted. Its liveness probe is `/health/live`, which runs no check, so a database outage does not restart the API pods. The database pod can only be reached from the API pods of the same release (NetworkPolicy), and every container runs as a non-root user with a read-only root file system, no Linux capabilities and the default seccomp profile.

### 6.5 Switch the version, promote and roll back

On a cluster without Argo CD, a new version is built and loaded as in 6.2 and deployed with its tag:

```bash
bash deploy/scripts/deploy.sh dev --values deploy/kind/local-images.values.yaml --set image.tag=1.0.0
helm history pocketadvisor --kube-context kind-pocketadvisor -n pocketadvisor-dev
```

This is not kept in Git, so it is for trying a version out (and for CI). The release an environment runs on record is the one in its values file, which changes only through a pull request: a release to `dev` and a promotion to `staging` copy published digests there, the same artifact moves on and is never rebuilt ([7.4](#74-releases-promotion-and-rollback)).

The rolling update starts the new pod first and removes the old one only when the new one is ready (`maxSurge: 1`, `maxUnavailable: 0`), so a version that never becomes ready leaves the old one serving, and `helm upgrade --wait` fails after the timeout. A failed release is not rolled back automatically, a person decides between a rollback and a fix:

```bash
helm history pocketadvisor --kube-context kind-pocketadvisor -n pocketadvisor-dev
helm rollback pocketadvisor <revision> --kube-context kind-pocketadvisor -n pocketadvisor-dev --wait
kubectl --context kind-pocketadvisor -n pocketadvisor-dev rollout status deployment/pocketadvisor-api
```

The `APP VERSION` column of `helm history` is only the `appVersion` metadata of the chart, so it stays `1.0.0` whatever image a revision runs. What actually runs is the image of the Deployments, which `deploy.sh` prints at the end:

```bash
kubectl --context kind-pocketadvisor -n pocketadvisor-dev get deployments \
  -o custom-columns='DEPLOYMENT:.metadata.name,IMAGE:.spec.template.spec.containers[0].image'
```

A rollback creates a new revision with the objects of the earlier one. It only lasts until the next `deploy.sh` with the faulty version. With Argo CD the rollback is a revert in Git instead ([7.4](#74-releases-promotion-and-rollback)). A rollback does not touch the database: the migrations a newer API version applied stay applied, so rolling back across a migration is only safe if the migration is backward compatible.

### 6.6 Checks

The same checks as the `chart-lint` CI job, without a cluster:

```bash
helm lint deploy/charts/pocketadvisor --values deploy/environments/dev/values.yaml
helm template pocketadvisor deploy/charts/pocketadvisor --namespace pocketadvisor-dev \
  --values deploy/environments/dev/values.yaml | kubeconform -strict -summary -kubernetes-version 1.37.0
trivy config --severity HIGH,CRITICAL deploy/charts/pocketadvisor
```

The `kind-deploy` CI job runs the whole of this section on the built images: it deploys `dev` and `staging`, switches `dev` to another version and rolls it back under load ([10.1](#101-load-tests)), deletes the database pod and checks that the data survived on the persistent volume, and deletes the API pod and checks that it is replaced. It finishes with the rotation drill of the token secrets ([5.9](#59-secret-management-and-rotation)).

### 6.7 Data and clean-up

The database is a StatefulSet whose volume claim (`data-pocketadvisor-db-0`) outlives the pod, a rollback and even `helm uninstall`, so the data survives all of them. It is only deleted with the namespace or the cluster:

```bash
helm uninstall pocketadvisor --kube-context kind-pocketadvisor -n pocketadvisor-dev   # keeps the data
kubectl --context kind-pocketadvisor delete namespace pocketadvisor-dev               # deletes the data and the Secrets
kind delete cluster --name pocketadvisor                                              # deletes everything
```

The persistent volume of Kind is a directory inside the node container, not a backup. Backups and restores are described in [10.2](#102-backup-and-restore).

## 7. Continuous delivery with Argo CD (GitOps)

The environments of section 6 can also be managed by [Argo CD](https://argo-cd.readthedocs.io), running in the same Kind cluster. Then what runs is decided only in Git: the desired state of each environment is the chart and its values file on `main`, Argo CD fetches it, compares it with the cluster and applies the difference, and nobody runs `helm` or `kubectl apply` against the environments.

| Path | Content |
|---|---|
| `deploy/argocd/install/` | The namespace of Argo CD and its settings (`argocd-cm.yaml`), applied by OpenTofu together with the upstream manifest of one pinned release (`deploy/opentofu/platform/argocd.tf`). |
| `deploy/argocd/bootstrap/` | The root Application and its project, the only two Argo CD objects that are not reconciled from Git; OpenTofu applies them. The root Application reconciles `deploy/argocd/apps` from `main`. |
| `deploy/argocd/apps/` | The `pocketadvisor` project and one Application per environment, so adding or changing an environment is a pull request as well. |
| `deploy/opentofu/platform/`, `deploy/scripts/wait-for-app.sh` | Install (or upgrade) Argo CD and hand the environments over to it, with OpenTofu ([9](#9-infrastructure-as-code-opentofu)); wait for a sync with its result. |
| `.github/workflows/release.yml` | Release management: proposes new releases and promotions as pull requests (7.4). |

Each step has one owner, and none of them does the next one's job:

| Step | Who | Evidence |
|---|---|---|
| Build, test, scan and publish the images | CI on `main` ([5](#5-continuous-integration)) | The digests, with signed build provenance and SBOM |
| Propose a release (which digests an environment runs) | The release workflow, as a pull request | The diff of the values file, the verified provenance, the change log |
| Approve it | A person, by merging the pull request, after CI passed on it | The merge commit on `main` |
| Apply it | Argo CD | Sync status, the synced revision, the operation result |
| Verify it | The PostSync smoke test, the probes, and a check from outside | Health status, the smoke test's log, `curl` |

### 7.1 Set up

The cluster, Argo CD, the Secrets of both environments (the one input that never comes from Git) and the root Application are provisioned with the two OpenTofu stacks, as described in [9.2](#92-set-up). The platform stack applies the root Application only after Argo CD runs and both environments have their Secrets. Then wait until the root and both environments are Synced and Healthy:

```bash
bash deploy/scripts/wait-for-app.sh pocketadvisor-root
bash deploy/scripts/wait-for-app.sh pocketadvisor-dev
bash deploy/scripts/wait-for-app.sh pocketadvisor-staging
```

To open the UI:

```bash
kubectl --context kind-pocketadvisor -n argocd port-forward service/argocd-server 8443:443
kubectl --context kind-pocketadvisor -n argocd get secret argocd-initial-admin-secret -o jsonpath='{.data.password}' | base64 -d
```

Then open `https://localhost:8443` and log in as `admin` (the certificate is self-signed). The environments are reachable on the same addresses as in section 6. The nodes pull the published images from GitHub Container Registry, so the packages must be public or the environment needs a pull Secret (6.2). An environment whose values file does not pin a release yet (empty tag and digests) stays Degraded until its first release pull request is merged (7.4).

The platform stack installs Argo CD v3.6.6 from the commit its tag pointed to and checks the manifest's SHA-256 before anything is applied, so a moved tag or a changed download cannot change what gets installed: a different manifest fails the plan. Planning again changes nothing, and upgrading Argo CD means changing the version, the commit and the checksum in `deploy/opentofu/platform/argocd.tf` together, in a reviewed commit ([9.5](#95-changes)). Argo CD does not manage itself here: its own installation belongs to OpenTofu, not to an Application.

### 7.2 How Argo CD applies a change

Every Application renders `deploy/charts/pocketadvisor` from `main` with the values file of its environment, as the Helm release `pocketadvisor` (so the objects have the same names as with `deploy.sh`), into its own namespace. Helm only renders the chart here: the lifecycle belongs to Argo CD, so there is no Helm release history, and `helm history` or `helm rollback` do not apply to these environments.

- **Polling.** The cluster runs on a developer machine, so GitHub cannot call a webhook. Argo CD checks the repository every minute (plus up to 30 seconds of jitter). *Refresh* in the UI checks at once.
- **Automated sync.** A new commit on `main` that changes the rendered manifest of an environment is applied without a manual step: the approval was the pull request. Failed syncs are retried five times, with a growing delay.
- **Self-heal.** A change made directly on the cluster (a `kubectl scale`, `edit` or `delete` of an object Argo CD manages) makes the Application OutOfSync, and Argo CD reverts it to what Git describes. An urgent change belongs in a pull request too, because changing the cluster by hand only lasts until the next reconciliation.
- **Prune.** An object removed from the chart is deleted from the cluster, after everything else was applied and healthy (`PruneLast`). The database volume claim is not an object of the chart, so pruning never deletes the data.
- **Smoke test.** Argo CD does not run Helm test hooks, so the chart's test pod is also an Argo CD `PostSync` hook. It runs after every sync, once all workloads are healthy, and checks the API's `/health` and the frontend's `config.js` through their Services. If it fails, the sync fails. The pod is kept until the next sync, so `kubectl logs pocketadvisor-smoke-test` shows the last result.
- **Restrictions.** The `pocketadvisor` project only allows this repository as a source, only the two namespaces as destinations, and only the kinds the chart renders (Deployment, StatefulSet, Service, Pod, NetworkPolicy, and the Namespace itself). Secrets are not on the list: Argo CD can neither create nor overwrite them, so a Secret that ended up in Git would make the sync fail instead of being applied. Objects in the namespaces that no Application owns are reported in the UI, except the two Secrets and the database volume claim.
- **One owner.** Argo CD marks every object it applies with a tracking annotation, and `deploy.sh` refuses to deploy into a namespace whose objects carry it, so Helm and Argo CD never write the same objects. Deleting an Application (or its file) does not delete the workloads, because the Applications have no resources finalizer: deleting an environment is a separate decision (7.6).

### 7.3 Check a release

A release is only done when all three of these hold, because each answers a different question:

```bash
bash deploy/scripts/wait-for-app.sh pocketadvisor-dev "$(git rev-parse origin/main)"
kubectl --context kind-pocketadvisor -n argocd get applications
kubectl --context kind-pocketadvisor -n pocketadvisor-dev logs pocketadvisor-smoke-test
curl -i http://localhost:5300/health
```

- **Sync status `Synced`, at the expected revision:** the cluster matches that commit of `main`. `OutOfSync` means the cluster differs from Git, either because a change is on its way or because of drift.
- **Last operation `Succeeded`:** the sync was applied and its PostSync smoke test passed.
- **Health status `Healthy`:** every Deployment and the StatefulSet finished its rollout and the probes pass. `Progressing` is a rollout still under way, `Degraded` a workload that failed (for example an image that cannot be pulled).

`wait-for-app.sh` waits for all three, prints every change of state, and fails as soon as the sync of the expected revision fails. `Synced` alone is not enough (the new pods may still be starting or failing), and neither is a `200` from the API (an old pod may still be answering during a rollout): the images of the Deployments show which release actually runs:

```bash
kubectl --context kind-pocketadvisor -n pocketadvisor-dev get deployments \
  -o custom-columns='DEPLOYMENT:.metadata.name,IMAGE:.spec.template.spec.containers[0].image'
```

### 7.4 Releases, promotion and rollback

The release of an environment is three lines of its values file: `image.tag` (the commit of `main` the images were built from, which also labels the pods) and the `digest` of the API and the web image, which decide what runs, because a tag can be moved. Only `.github/workflows/release.yml` writes these lines, always in a pull request to `main`:

```
push to main ─ CI: build, test, scan, publish ─ release workflow ─ PR "Released <commit> to dev."
                                                                       │ CI on the PR, review, merge
                                                                       ▼
                                                     Argo CD syncs dev ─ smoke test
release workflow, by hand: staging ─ PR "Promoted <commit> to staging." ─ merge ─ Argo CD syncs staging
```

- **Release to dev (automatic).** After every successful CI run of a push to `main`, the workflow resolves the two digests that `publish` pushed for that commit and verifies their build provenance with `gh attestation verify`: signed by `ci.yml` of this repository, for exactly that commit of `refs/heads/main`, on a GitHub-hosted runner. An image pushed by hand, or built from another branch, is rejected. It then opens a pull request that changes the three lines in `deploy/environments/dev/values.yaml`, with the change log of `Backend/` and `Frontend/` since the release dev runs. If neither directory changed (a commit with only documentation, chart or environment changes, including the merge of a release pull request itself), the images have the same content and nothing is proposed.
- **Promotion to staging (by hand).** *Actions > release > Run workflow*, environment `staging`. It copies the tag and the digests that `dev` runs into `deploy/environments/staging/values.yaml`, verifies the same provenance again, and opens the pull request. The digests are copied, not looked up again by tag, so staging runs exactly the artifact that ran in dev; there is no build for staging.
- **Choosing a version (by hand).** The same workflow with environment `dev` and the full SHA of a commit of `main` proposes that commit's images for dev, for example an earlier one.
- **Approval.** Merging the pull request is the release decision. The workflow starts CI on the release branch itself, so the pull request gets its required checks (5.6) like any other, including the Helm chart checks with the new values and the Argo CD sync job. The merge to `main` is applied by Argo CD within about a minute.
- **Rollback.** Revert the release pull request's commit (`git revert`, as a pull request to `main`): the values file returns to the previous digests and Argo CD rolls the Deployments back to them. A revert keeps the history: the faulty release and its rollback both stay on record. The Rollback button of Argo CD is not used: it is disabled while automated sync is on, and it would only change the cluster, not the desired state in Git, so the next sync would bring the faulty release back. Neither way touches the database: the migrations a newer API version applied stay applied, so rolling back across a migration is only safe if the migration is backward compatible.

The workflow needs one repository setting: *Settings > Actions > General > Workflow permissions > Allow GitHub Actions to create and approve pull requests*. It only creates them. Approving and merging stays with a person. The workflow has its own permissions (`contents: write` for the release branch, `pull-requests: write`, `actions: write` to start CI, and read access to the packages and the attestations), while CI keeps its read-only defaults. The release pull requests go to `main`, the branch Argo CD follows, so `dev` gets the new values files with the next merge of `main` into `dev`, as with any other change on `main`.

### 7.5 Evidence in CI

The `argocd` job of CI ([5.1](#51-jobs)) runs this section on every pull request and push, on the images built by that run: it installs the pinned Argo CD and the Secrets into a fresh Kind cluster with the platform stack of OpenTofu, creates the project and the Applications of `deploy/argocd/apps` with only the revision (this commit instead of `main`) and the images (the built ones instead of the published ones) changed, and waits with `wait-for-app.sh` until both environments are Synced and Healthy at that commit and the smoke test passed. Then it scales the staging frontend to four replicas and deletes the dev frontend's Service by hand, and checks that Argo CD scales it back to the two replicas of Git and recreates the Service, without anyone running a command. It also fails if the project allows Secrets, and if a new plan of the platform stack finds anything to change after all of this. The root Application is not part of this job, because it follows `main` by design; the `opentofu` job checks the hand-over to it ([9.7](#97-evidence-in-ci)).

### 7.6 Limits and clean-up

- The chart and the values files are read from `main` by both environments. A chart change therefore reaches dev and staging with the same merge. Only the images go through dev first. CI (the Kind deployment and the Argo CD sync job) tests a chart change on both environments before the merge.
- Argo CD polls GitHub, so a merged change takes up to about 90 seconds to be noticed. A webhook would need the cluster to be reachable from GitHub.
- The cluster is a single Kind node with a single Argo CD instance, without high availability or backups of its own. Its state can be rebuilt at any time from Git with the two OpenTofu stacks ([9](#9-infrastructure-as-code-opentofu)), apart from the data in the database volumes; the Secrets come from the inputs of the platform stack.

To stop Argo CD from managing an environment, delete the root Application first (otherwise it recreates the others from Git), then the environment's Application: the workloads keep running. They still carry Argo CD's tracking annotation, so `deploy.sh` keeps refusing until they are deleted with `kubectl delete deployment,statefulset,service,networkpolicy -l app.kubernetes.io/part-of=pocketadvisor` in that namespace. The volume claim and the Secrets stay. Deleting the namespace deletes the environment with its data:

```bash
kubectl --context kind-pocketadvisor -n argocd delete application pocketadvisor-root pocketadvisor-dev pocketadvisor-staging
kubectl --context kind-pocketadvisor delete namespace pocketadvisor-dev     # deletes the data and the Secrets
kubectl --context kind-pocketadvisor delete namespace argocd                # removes Argo CD (the CRDs stay)
```

On the cluster that OpenTofu manages, the root Application, the namespaces and Argo CD belong to the platform stack: the next plan proposes to create them again. Removing them for good is a change of the configuration ([9.5](#95-changes)).

## 8. Observability

The API measures itself, and a local stack collects and shows what it measures: [Prometheus](https://prometheus.io) scrapes the metrics and evaluates the SLIs and the alerts, [Grafana Alloy](https://grafana.com/docs/alloy/) ships the container logs to [Loki](https://grafana.com/docs/loki/), and [Grafana](https://grafana.com/docs/grafana/) shows both on provisioned dashboards. What each signal means, the measurement contract of the SLIs, the SLOs with their error budget policy, and a runbook for every alert are in [Documentation/OBSERVABILITY.md](Documentation/OBSERVABILITY.md).

| Path | Content |
|---|---|
| `Backend/PocketAdvisor.WebApplication/Extensions/TelemetryExtensions.cs` | The OpenTelemetry metrics and the Prometheus endpoint on the metrics port. |
| `Backend/PocketAdvisor.WebApplication/Telemetry/` | The application's own metrics (the exchange rate worker). |
| `Backend/PocketAdvisor.WebApplication/Middlewares/RequestLoggingMiddleware.cs` | One structured log event per request, with the route template and the trace ID. |
| `deploy/observability/prometheus/` | The scrape configuration, the SLI recording rules and alerts (`rules/`), and their tests (`tests/`). |
| `deploy/observability/loki/`, `alloy/` | The log storage and the log collector. |
| `deploy/observability/grafana/` | The data sources and the two dashboards, provisioned read-only. |

### 8.1 Signals of the API

- **Metrics.** The API exports the request metrics of ASP.NET Core (rate, status code and duration by route template), the connections of Kestrel, the decisions of the rate limiter, its calls to the Frankfurter and Resend APIs, the CPU, memory, garbage collection and thread pool of the .NET runtime, and the outcome and the time of the last success of the exchange rate worker. They are served only on the metrics port `9464` (`Telemetry:MetricsPort`), at `/metrics`: the API port answers `/metrics` with 404, and the metrics port answers everything else with 404. The port is decided by the local port of the connection, not by the `Host` header, which a client could fake. Compose publishes it on `127.0.0.1` only, and in Kubernetes no Service exposes it.
- **Logs.** One JSON object per line on the console (`Logging:Console` in `appsettings.json`), with the logging scopes, so every event of a request carries its W3C trace ID. Every finished request is one event with its method, route template, status code, duration and trace ID; the requested path, its identifiers and the query string are never logged. The `traceId` of an error response contains the same trace ID, so a reported error leads to its log events.

The local backend of [2.4](#24-run-the-backend) serves the metrics too:

```bash
curl -s http://localhost:9464/metrics | grep '^http_server_request_duration_seconds_count'
```

### 8.2 Start the stack

The stack is the `observability` profile of `docker-compose.yml`, so it only starts when asked for, next to the containers of [2.5](#25-run-the-backend-in-docker-alternative-to-24) and [3.3](#33-run-the-frontend-in-docker-alternative-to-32):

```bash
docker compose --profile observability up -d --build --wait
```

| Address | What |
|---|---|
| `http://localhost:3000` | Grafana. It opens on the *PocketAdvisor - Service overview* dashboard; *PocketAdvisor - SLOs and error budgets* is linked from it. There is no login: anonymous users are Editors, so they can use Explore, but the data sources and the dashboards are provisioned from Git and cannot be saved from the UI, and nothing is kept between restarts. |
| `http://localhost:9090` | Prometheus: *Targets* shows the scrape of the API, *Alerts* the alerts, *Query* any PromQL. |
| `http://localhost:3100` | The Loki API (Grafana queries it). |

The ports can be changed with `GRAFANA_PORT`, `PROMETHEUS_PORT` and `LOKI_PORT` in `.env`, and all of them are published on `127.0.0.1` only. Prometheus keeps 35 days of data in the `prometheus_data` volume, because the SLOs are measured over 30 days; Loki keeps 7 days of logs in `loki_data`. `docker compose --profile observability down` stops the stack and keeps the data, `down -v` deletes it with the database data.

Alloy reads the logs of the `api`, `web` and `db` containers of this Compose project through the Docker socket. The socket is mounted read-only, but that only protects the file: whoever can use the Docker API controls the host, so the collector is meant for a developer machine or a CI runner.

### 8.3 Find something in the logs

In Grafana, *Explore* with the *Loki* data source:

```logql
{service="api", level=~"Warning|Error"}                                    # warnings and errors of the API
{service="api"} | json | Category="PocketAdvisor.WebApplication.Middlewares.RequestLoggingMiddleware" | State_StatusCode >= 500
{service="api"} | trace_id="4bf92f3577b34da6a3ce929d0e0e4736"              # every event of one request
```

The trace ID of the last query is the middle part of the `traceId` of an error response (`00-<trace ID>-<span ID>-00`).

### 8.4 Checks

The same checks as the `observability-config` CI job, with the images of `docker-compose.yml` (Bash; in PowerShell use `${PWD}` the same way):

```bash
docker run --rm --entrypoint promtool -v "$PWD/deploy/observability/prometheus:/etc/prometheus:ro" \
  prom/prometheus:v3.17.0 check config /etc/prometheus/prometheus.yml
docker run --rm --entrypoint promtool -v "$PWD/deploy/observability/prometheus:/etc/prometheus:ro" \
  prom/prometheus:v3.17.0 test rules /etc/prometheus/tests/pocketadvisor.test.yml
docker run --rm -v "$PWD/deploy/observability/loki/loki.yml:/etc/loki/loki.yml:ro" \
  grafana/loki:3.7.11 -config.file=/etc/loki/loki.yml -verify-config
docker run --rm -v "$PWD/deploy/observability/alloy/config.alloy:/etc/alloy/config.alloy:ro" \
  grafana/alloy:v1.22.1 fmt /etc/alloy/config.alloy
python3 .github/scripts/check_observability.py
```

`promtool test rules` runs the recording rules and the alerts on synthetic series: healthy traffic, 5xx errors, slow requests, a restart of the API (a counter reset), no traffic at all, too little traffic to page, a stale and a never-updated worker, a failing scrape and a missing target. A change of a rule needs a case there. `check_observability.py` fails if a dashboard queries a recording rule that does not exist, uses a data source that is not provisioned, or links to a runbook section that `Documentation/OBSERVABILITY.md` does not have.

The `integration-tests` CI job ([5.1](#51-jobs)) runs the stack next to the image under test and checks the whole data path after the tests: Prometheus scrapes the API and every rule evaluates without an error, the traffic, availability, latency and freshness SLIs have values, Loki has the request log of the API, and Grafana provisioned both dashboards.

### 8.5 Limits

The stack runs with Docker Compose on the developer machine. The Kubernetes environments of [6](#6-kubernetes-kind-and-helm) declare the metrics port of the API pod (`metrics`, 9464), but no Prometheus runs in the Kind cluster, so they are not observed yet. There is no Alertmanager: the alerts are visible in Prometheus and on the SLO dashboard, but they are not delivered anywhere. Both are listed with the other limits in [Documentation/OBSERVABILITY.md](Documentation/OBSERVABILITY.md).

## 9. Infrastructure as code (OpenTofu)

The platform the environments run on is declared in [OpenTofu](https://opentofu.org) under `deploy/opentofu`, and created, changed and checked with a plan and an apply instead of a sequence of commands: the Kind cluster, Argo CD, the namespaces and Secrets of the environments, and the hand-over to Argo CD. What runs on that platform (the workloads and their versions) stays with Git and Argo CD ([7](#7-continuous-delivery-with-argo-cd-gitops)).

| Path | Content |
|---|---|
| `deploy/opentofu/cluster/` | The cluster stack: the Kind cluster, translated from `deploy/kind/cluster.yaml`. |
| `deploy/opentofu/platform/` | The platform stack: Argo CD (`argocd.tf`), the namespaces and Secrets of the environments (`environments.tf`), the root Application (`bootstrap.tf`), and the check of the target cluster (`target.tf`). |
| `deploy/opentofu/*/.terraform.lock.hcl` | The exact provider releases and their checksums, committed. |
| `deploy/opentofu/platform/secrets.auto.tfvars.example` | The template of the secret inputs. The filled-in copy is git-ignored. |
| `.github/scripts/install-opentofu.sh`, `opentofu-*.sh` | The pinned OpenTofu release of CI, and the plan, apply and check steps of the CI jobs. |

### 9.1 What OpenTofu manages, and what it does not

Every object has exactly one owner. Two tools that both write an object would undo each other's changes, and each would report the other's change as drift.

| Layer | Owner | Declared in |
|---|---|---|
| The Kind cluster: node, pinned node image, port mappings | OpenTofu, cluster stack | `deploy/kind/cluster.yaml` |
| Argo CD: the pinned release and its settings | OpenTofu, platform stack | `platform/argocd.tf`, `deploy/argocd/install/` |
| The namespace and the two Secrets of each environment | OpenTofu, platform stack | `platform/environments.tf`; the values are inputs, never in Git |
| The root Application and its project | OpenTofu, platform stack | `deploy/argocd/bootstrap/` |
| The environments' project and Applications, the workloads and the versions they run | Argo CD, from `main` | `deploy/argocd/apps/`, the chart, `deploy/environments/` |
| The images | CI ([5](#5-continuous-integration)) | |
| The data in the database volumes | Nobody declares it: it is copied by `backup-database.sh` and brought back by `restore-database.sh` ([10.2](#102-backup-and-restore)) | |

Argo CD never writes what OpenTofu manages: its projects do not allow Secrets, and `CreateNamespace` only creates a namespace that does not exist yet. CI checks the boundary from the other side: after Argo CD synced both environments and reverted the manual changes of the self-heal test, a new plan of the platform stack must find nothing to change ([9.7](#97-evidence-in-ci)).

The decisions behind the layout:

- **A local cluster, not a cloud account.** The system serves a single user, and the environments already run in Kind. A cloud account would add costs, a second set of credentials and a target that is always on, without changing what the configuration shows. Only the cluster stack knows that the cluster is Kind; the platform stack talks to Kubernetes through its API alone, so for a managed cluster only the cluster stack (and the backend of the state, [9.4](#94-state-encryption-and-locks)) would change. The decision is worth revisiting once the application has to be reachable from outside the developer machine.
- **Two stacks with two states.** The providers of the platform stack need a running cluster already at plan time: they read its nodes (`target.tf`) and the objects of Argo CD. Configured from a cluster created in the same stack, they would have no target in the first plan. Separate states also separate the consequences: a new Argo CD pin cannot plan a replacement of the cluster, and the state of the cluster holds only its admin credentials, while the application secrets are only in the state of the platform. The two stacks are connected by the context name `kind-pocketadvisor` alone, and `target.tf` checks that the nodes behind that name are the nodes of this cluster, because a context is only a label in the kubeconfig.
- **`cluster.yaml` stays the one description of the cluster.** The cluster stack reads it with `yamldecode`, so the cluster of a developer and the throwaway clusters of CI (`helm/kind-action`, from the same file) cannot drift apart. A field the stack does not translate fails the plan instead of being dropped (a precondition, tested in CI).
- **Argo CD from the pinned upstream manifest**, with the same pin as before (version, commit, SHA-256), not from a Helm chart: the installed objects stay exactly the reviewed release. The checksum is a postcondition of the download, so a different manifest fails the plan before anything is applied.
- **The `alekc/kubectl` provider for the Argo CD objects.** `kubernetes_manifest` of the Kubernetes provider needs the CustomResourceDefinition of an object at plan time, so it cannot plan an Application on a cluster where Argo CD is not installed yet. Namespaces and Secrets use the Kubernetes provider.
- **No modules.** Each stack is used exactly once; a module boundary would only add inputs and outputs. A second cluster would be the reason to introduce one.

### 9.2 Set up

Prerequisites: [OpenTofu](https://opentofu.org/docs/intro/install/) 1.12, Docker Desktop running, and `kubectl` and a bash shell for the checks. The kind CLI is not needed on this path: the provider brings the kind library.

The inputs, none of which is ever committed:

- **The passphrase of the state**, at least 16 characters, from a password manager, as an environment variable. It is the key to the encrypted state ([9.4](#94-state-encryption-and-locks)), so it is not kept next to it:

  ```bash
  read -rs TF_VAR_state_passphrase && export TF_VAR_state_passphrase    # bash
  ```
  ```powershell
  $env:TF_VAR_state_passphrase = Read-Host -MaskInput 'State passphrase'  # PowerShell 7
  ```

- **The database credentials of each environment**: copy `deploy/opentofu/platform/secrets.auto.tfvars.example` to `secrets.auto.tfvars` in the same directory (git-ignored) and fill it in with the credentials of the SecureStore ([6.3](#63-create-the-secrets)).
- **The SecureStore**: the backend's own `secrets.bin` and `secrets.key` by default ([2.2](#22-obtain-the-key-file-existing-store) / [2.3](#23-create-your-own-store-independent-setup-only)); another store per environment in `secure_store_files`.

Then, from the repository root, each stack with a saved and reviewed plan ([9.3](#93-plan-review-apply)):

```bash
tofu -chdir=deploy/opentofu/cluster init
tofu -chdir=deploy/opentofu/cluster plan -out=tfplan
tofu -chdir=deploy/opentofu/cluster apply tfplan
kubectl --context kind-pocketadvisor get nodes

tofu -chdir=deploy/opentofu/platform init
tofu -chdir=deploy/opentofu/platform plan -out=tfplan
tofu -chdir=deploy/opentofu/platform apply tfplan

bash deploy/scripts/wait-for-app.sh pocketadvisor-root
bash deploy/scripts/wait-for-app.sh pocketadvisor-dev
bash deploy/scripts/wait-for-app.sh pocketadvisor-staging
```

The apply of the platform only ends once every Argo CD component has finished its rollout, and the root Application is applied only after Argo CD runs and the Secrets of every environment exist. An apply shows that the objects exist; that the hand-over worked is shown by `wait-for-app.sh` ([7.3](#73-check-a-release)). `tofu -chdir=deploy/opentofu/platform output` prints these commands and the port-forward of the Argo CD UI ([7.1](#71-set-up)).

**A cluster set up before this section** (with `kind create cluster` and `create-secrets.sh`) is not adopted by the cluster stack. Either delete it (`kind delete cluster --name pocketadvisor`, which deletes its data too) and start from the cluster stack, or keep it and use only the platform stack, which works on any cluster named `pocketadvisor`. In the second case, import the namespaces and Secrets that already exist before the first apply, otherwise it fails with "already exists" (the same three lines for `staging`). The Argo CD objects need no import: the server-side apply takes over their fields.

```bash
tofu -chdir=deploy/opentofu/platform import 'kubernetes_namespace_v1.environment["dev"]' pocketadvisor-dev
tofu -chdir=deploy/opentofu/platform import 'kubernetes_secret_v1.database["dev"]' pocketadvisor-dev/pocketadvisor-database
tofu -chdir=deploy/opentofu/platform import 'kubernetes_secret_v1.secure_store["dev"]' pocketadvisor-dev/pocketadvisor-secure-store
```

### 9.3 Plan, review, apply

A change is always planned into a file, the file is read, and exactly that file is applied: `apply tfplan` does not plan again and does not ask again, so the review happens before it. A plan made from other inputs, or after the cluster changed, is a different plan, and the stale one is rejected.

What to read in a plan:

- **The target.** The platform stack checks the nodes behind its context before it plans anything (`target.tf`). A plan that suddenly creates everything usually means an empty or different state, or another cluster, not that the objects disappeared.
- **The actions, not the summary.** `+` creates, `~` updates in place, `-` deletes, `-/+` replaces (delete, then create). A replaced Secret only means a short gap, but a destroyed namespace or cluster takes the data with it, so those plans fail on `prevent_destroy` instead of being applied ([9.5](#95-changes)). The values of the Secrets are shown as `(sensitive value)`: only the fact that they change is visible.
- **Unknown values** (`(known after apply)`) are normal for objects that do not exist yet.

`-detailed-exitcode` gives the result of a plan to a script: `0` no changes, `2` changes (a success, not an error), `1` an error. The CI scripts read it that way. For a summary of a saved plan, only the addresses and actions are needed, and only they leave the machine: the full JSON of a plan contains the secret values, so it never goes into an issue, a log or an AI chat.

```bash
tofu -chdir=deploy/opentofu/platform show -json tfplan | jq -r '.resource_changes[] | "\(.change.actions | join(",")) \(.address)"'
```

### 9.4 State, encryption and locks

- **Local state.** Each stack keeps its state in `terraform.tfstate` in its own directory, git-ignored. One person changes one cluster on one machine, so a remote backend would add a service and its credentials without a second writer to coordinate. The local backend still locks the state during an operation, so two runs on the same machine cannot write it at the same time.
- **Encrypted state and plans.** The state of the cluster holds the client key of its admin user, the state of the platform the database passwords and the SecureStore key of every environment, and a saved plan the same values. Both stacks encrypt the state and every saved plan with AES-GCM, with a key derived from the passphrase (PBKDF2), and `enforced = true` means that an unencrypted state or plan is never written. `sensitive` only hides a value in the output of the CLI; the encryption is what protects the files. The Kind provider also writes a kubeconfig with the same admin key next to the cluster stack (`deploy/opentofu/cluster/pocketadvisor-config`, git-ignored); `kubectl` uses the context it merged into your own kubeconfig.
- **Losing the state or the passphrase** does not change the cluster, but OpenTofu no longer knows which objects it manages. The platform objects can be imported again ([9.2](#92-set-up)); the cluster cannot be adopted by the cluster stack, so it would have to be recreated, which loses the data. The encrypted state files can be copied to a backup as they are; the passphrase is kept apart from them.
- **The dependency lock** (`.terraform.lock.hcl`) records the exact provider releases and their checksums. CI initialises with `-lockfile=readonly`, so a provider that is not the reviewed one fails instead of being installed. A provider update is a change of its own: `tofu init -upgrade`, then `tofu providers lock -platform=windows_amd64 -platform=linux_amd64 -platform=darwin_arm64` so the file has the checksums of every system, then a new plan, in one reviewed commit. Deleting the lock file is never the fix for an init error. The state lock and the dependency lock protect different things: the first, the state against a second writer; the second, the choice of the providers.

### 9.5 Changes

- **Rotate a Secret.** Replace `secrets.bin` (or the password in `secrets.auto.tfvars`), plan, and the plan shows an in-place update of that Secret. After the apply, restart the API (`kubectl --context kind-pocketadvisor -n pocketadvisor-<env> rollout restart deployment/pocketadvisor-api`): a running pod does not read a changed Secret. A new database password has to be set in PostgreSQL first ([5.9](#59-secret-management-and-rotation)).
- **Upgrade Argo CD.** Change the version, the commit and the SHA-256 in `argocd.tf` together. The plan lists every object of the release that changes, and the apply waits for the rollouts. Going back is a revert and a new plan, but read the release notes first: a newer release may have migrated objects that the older one cannot read.
- **Add an environment.** Its values file and Application ([7](#7-continuous-delivery-with-argo-cd-gitops)), its name in `environments` and its credentials in `secrets.auto.tfvars`. The plan shows one namespace and two Secrets to create.
- **Rename an address.** A `moved` block keeps the object, otherwise the plan deletes the old address and creates the new one.
- **Remove an environment, change or delete the cluster.** Every change of a Kind cluster (node image, port mapping) replaces it, and deleting a namespace deletes the environment's database, so these plans fail on `prevent_destroy`. When it is really intended, it is a deliberate change: take the environment out of Argo CD first ([7.6](#76-limits-and-clean-up)), save the data that matters, remove the guard in the same reviewed change, read the plan (it must show the destroy or the replacement and nothing else), apply, and put the guard back.

### 9.6 Drift

A change made outside OpenTofu (a deleted Secret, an edited `argocd-cm`) shows up in the next plan as an action that brings the object back to the configuration. Then a person decides: if the configuration is still right, the apply restores it; if the change should stay, the configuration is changed to match, and then planned again. `tofu plan -refresh-only` shows only how the state differs from the cluster, without proposing changes to the objects. Fields that the configuration does not declare are not drift: Argo CD writes its own keys into `argocd-secret`, for example, and the plan ignores them.

Unlike Argo CD, OpenTofu does not reconcile continuously: it finds drift only when someone plans. CI plans on every run, but on its own fresh clusters. On the developer machine, plan before every change, and a plan with changes that nobody made in the configuration is the drift to explain first.

### 9.7 Evidence in CI

- **`opentofu-static`** (stage 1): `tofu fmt -check`, `tofu validate` of both stacks with exactly the providers of the lock files, and a Trivy misconfiguration scan of the configurations.
- **`opentofu`** (next to the build, on a clean runner): first a negative control, a `cluster.yaml` with an untranslated field that the plan must reject with the expected message. Then the cluster from a saved plan, compared with `cluster.yaml` (the Kubernetes version of the pinned node image, every port mapping on its loopback address), and a second plan that must find no changes. Then the platform with the root Application, which must become Synced and Healthy, and again a second plan without changes. Last, drift: the `dev` database Secret is deleted by hand, and the next plan must create exactly that Secret and nothing else (exit code `2`), its apply must restore it, and the plan after it must be empty.
- **`argocd`**: the platform stack prepares Argo CD and the Secrets of the cluster it tests, without the root Application (`bootstrap_root_application = false`), which follows `main` while the job tests the commit. After the syncs and the self-heal test, a plan must find no changes.

What this does not show: a run on Windows, the developer's system (CI runs on Linux); that the passphrase and the state are kept safe; and the recovery of the data in the database volumes, which nothing backs up yet.

### 9.8 Limits and clean-up

- The state is local, on one machine. There is no shared state and no automatic backup of it.
- Drift on the developer's cluster is only found by a plan; nothing plans on a schedule there.
- The node image is pinned for kind v0.33.0, but the provider brings its own kind library. A provider update is therefore tested by the `opentofu` job (it creates a cluster from the pinned image) before it can be merged.
- `install-opentofu.sh` pins OpenTofu by version and SHA-256 like Trivy. Updating it means changing both values and `required_version` in both stacks together.

To delete everything, including the data: `kind delete cluster --name pocketadvisor`, then delete `terraform.tfstate` and its backups in both stack directories, because they describe a cluster that no longer exists. A `tofu destroy` stops on `prevent_destroy` by design ([9.5](#95-changes)).

## 10. Reliability and recovery

The SLOs of [8](#8-observability) say what "working" means; this section shows with measurements that the system keeps or regains that state when something goes wrong: under load, during a release and a rollback, when the database is lost for a moment, and when its data is lost for good. Every claim here is checked by the `kind-deploy` CI job on the built images, and its numbers are in the job summary of each run.

| Path | Content |
|---|---|
| `deploy/load/k6/api-load.js` | The k6 load test: the measurement contract, the profiles and the SLO thresholds. |
| `deploy/scripts/load-test.sh` | Runs it against an environment, through the same port mapping as a browser. |
| `deploy/scripts/backup-database.sh`, `restore-database.sh` | The backup of a database and its restore. |
| `.github/scripts/backup-restore-drill.sh`, `install-k6.sh` | The restore drill of CI, and the pinned k6 release. |
| [Documentation/postmortems/](Documentation/postmortems/) | The postmortems of incidents, with their actions. |

### 10.1 Load tests

A measurement is only comparable to another one under the same conditions, so they are fixed in the script, not chosen per run:

| | Choice | Why |
|---|---|---|
| Operation | One iteration is `GET /api/accounts` (balances aggregated in SQL) and `GET /api/categories` as the demo user, logged in once in `setup()` | The read path every page of the frontend starts with. The login allows 5 requests per minute ([Documentation](Documentation/DOCUMENTATION.md)), so a login per iteration would measure the rate limiter. |
| Load model | Open: `constant-arrival-rate`, 10 iterations/s (20 requests/s) for 60 s | In a closed model the load drops when the API slows down, which hides the slowdown. Here iterations start on time; those that cannot start are counted in `dropped_iterations`. |
| Thresholds | `http_req_failed` < 0.5%, `http_req_duration` p99 < 500 ms, `dropped_iterations` < 1, `checks` > 99.5% | The availability and latency SLOs of [Documentation/OBSERVABILITY.md](Documentation/OBSERVABILITY.md), applied to one run. The p99 covers all requests, not only the successful ones, so failing fast cannot look like getting faster. A run that did not deliver the planned load fails instead of passing with less. |
| Timeout | 5 s per request | A hanging request becomes a failed one instead of stretching the run. |
| Where | From the runner (or the developer machine) to the NodePort of `dev` | The path of a browser. The client-side duration includes the network and kube-proxy, so it is stricter than the SLI measured in the API. |

20 requests/s is far above what one user produces, which is the point: it shows the headroom, and a release or a failure under it touches many requests, so a single bad one shows up.

```bash
deploy/scripts/load-test.sh dev                          # baseline, gated by the SLOs
RATE=20 DURATION=2m deploy/scripts/load-test.sh dev       # the same contract at another rate
deploy/scripts/load-test.sh dev experiment                # no thresholds, only measures
```

The summary is written to `load-results/` (git-ignored). k6 exits with 99 if a threshold, that is an SLO, was missed. k6 itself has to be installed (`install-k6.sh` pins it for CI, by version and SHA-256, like Trivy).

What CI runs, in this order, against `dev`:

| Step | Profile | What has to hold |
|---|---|---|
| Baseline load test | `baseline` | The SLO thresholds. This is the reference for the later runs. |
| Switch dev to another version, then roll it back | `release`, for 240 s around the switch and the rollback | The same thresholds while pods are replaced twice. A request that hangs or fails on a pod that is shutting down fails the step. The step also fails if the measurement ended before the rollback did, because then it did not cover it. This is the lasting control of the [rollback incident](Documentation/postmortems/2026-12-13-rollback-requests-hang.md). |
| Lose the database pod under load | `experiment` for 120 s, the database pod deleted after 20 s | Nothing during the outage: errors are expected and measured. The job summary shows the failed requests and when the database and the API were ready again. Then a new `baseline` run must pass, which is the evidence of the recovery, not only a Healthy answer. |

The failure injection answers a question with a known answer in a measurable way. With one database instance (a deliberate choice for a single user, [6](#6-kubernetes-kind-and-helm)), losing its pod means the API cannot serve the read path until the new pod is ready. What the experiment adds is the size of that window under load, whether the API returns to normal without a restart, and whether anything stays broken afterwards, which the recovery baseline would show.

### 10.2 Backup and restore

The volume of the database outlives its pod ([6.7](#67-data-and-clean-up)), but it is lost with the claim, the node or the cluster, and a wrong change of the data is on it at once. A backup is a copy that is independent of all of these.

```bash
deploy/scripts/backup-database.sh dev                          # into backups/ (git-ignored)
deploy/scripts/backup-database.sh dev /path/off/this/machine
deploy/scripts/restore-database.sh dev backups/dev-<time>.dump   # asks for the environment name
```

**The backup** is `pg_dump` in the database pod, in the custom format, streamed to the machine that runs the script. `pg_dump` reads one consistent snapshot, so the API keeps running. The written file is read back with `pg_restore --list` before it gets its final name, and a SHA-256 file is written next to it, so a truncated or corrupt file fails at the backup, not on the day it is needed. The dump contains the password hashes and the refresh tokens of the users, so it is kept out of Git and has to be stored like a secret.

**The restore** never overwrites the current database in place:

1. The dump must match its `.sha256` file.
2. It is restored into a new database next to the current one, in one transaction, so it arrives completely or not at all.
3. The restored database must contain the migration history of the API.
4. Only then are the two swapped: new connections to the current database are refused, its sessions ended, it is renamed to `<name>_before_restore_<time>`, and the restored one takes its name. The API reconnects by itself.

A failed restore therefore leaves the current data untouched, and a finished one can be undone with the same swap in the other direction, because the previous database is kept until it is dropped by hand (the script prints the command). Nothing on the Kubernetes side is changed, so the restore works the same on an environment managed by Argo CD, whose self-heal would undo a scaled-down API. The price is that requests during the swap, well under a second, fail.

**The drill** (`backup-restore-drill.sh`, in CI after the pod replacements) loses what the backup is for:

| Step | Evidence |
|---|---|
| Account A is created, the row count of every table is recorded, a backup is taken. | |
| Account B is created after the backup. | |
| The StatefulSet and the claim of the database are deleted, and `dev` is installed again on a new, empty volume. | The drill accounts are not in the new database: the data is really lost. |
| The backup is restored. | Every table has the row counts recorded at the backup. Account A is back and account B is not. |

The job summary reports the time from the loss to the verified data, which is the measured recovery time for this environment, and the time between the backup and the loss.

**The objectives this gives.** The recovery point (how much data a loss can take) is the time since the last backup: account B shows that what was written after it is gone. Backups are taken by hand, so for this single-user deployment the recovery point objective is "the last backup the user took", and taking one before a risky change (a migration, a restore, an upgrade of PostgreSQL) is part of that change. The recovery time is what the drill measures, a few minutes on a CI runner, most of it the reinstall.

### 10.3 Limits

- **Backups are taken by hand and stored where the script is run.** There is no schedule and no copy in a second location. A scheduled backup (a CronJob that writes to storage outside the cluster) would turn the recovery point into a number; it needs that storage first, which this local setup does not have.
- **The restore drill runs on `dev`, not on `staging`.** `staging` has the same chart and scripts, but no data that CI could check without the credentials of a real user.
- **The load tests run in CI, on a shared runner.** Absolute numbers vary between runs; the thresholds are far enough from the usual values that this does not decide a pass or a fail. Comparisons between runs use the artifacts of the same job.
- **One API replica and one database instance.** They are deliberate ([6](#6-kubernetes-kind-and-helm), the in-memory rate limiter and the single user), so the loss of either is a short outage by design. The load tests measure its size instead of hiding it.
