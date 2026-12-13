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

![Secret scan: Trivy](https://img.shields.io/badge/secret%20scan-Trivy-1904DA?logo=trivy)
![Dockerfile lint: hadolint](https://img.shields.io/badge/Dockerfile%20lint-hadolint-2496ED?logo=docker&logoColor=white)
![Actions pinned by SHA](https://img.shields.io/badge/actions-pinned%20by%20SHA-2088FF?logo=githubactions&logoColor=white)

A personal finance management web app for tracking income, expenses, and transfers across multiple accounts.

## Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download)
- [Node.js 26 and npm 11+](https://nodejs.org) (the version is in `Frontend/.nvmrc`, so `nvm use` or `fnm use` in `Frontend/` picks it)
- [Docker Desktop](https://www.docker.com/products/docker-desktop) (for the database and, optionally, the containerized backend and frontend)
- For the Kubernetes environments only ([6](#6-kubernetes-kind-and-helm)): [kind](https://kind.sigs.k8s.io/docs/user/quick-start/#installation) v0.33.0, [kubectl](https://kubernetes.io/docs/tasks/tools/) 1.37 and [Helm](https://helm.sh/docs/intro/install/) v4.3, and a bash shell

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
| `Api` | One fixture per area: `ApplicationTests` (health, Swagger hidden, every migration applied, no model change without a migration, no seed data, the exchange rates stored by the background worker), `UserTests` (registration, email verification, password reset), `SessionTests` (login, the JWT, forged and altered tokens, the refresh token cookie, rotation and logout), `RateLimitingTests`, `AccountTests`, `CategoryTests` (including the merge of personal categories into a new global one), `ItemTests` and `TransactionTests`. Every area also checks that a user cannot see or change the data of another user. |
| `Infrastructure` | The settings, the routes, the HTTP assertions, the client of the email stub, the exchange rates of the exchange rate stub with the wait for the worker to store them, the database access and the shared test steps. |

**Running them locally.** Stop the stack of [2.5](#25-run-the-backend-in-docker-alternative-to-24) first, because the test stack uses the same host ports, or set `POSTGRES_PORT`, `API_PORT` and `RESEND_STUB_PORT` (and the matching `POCKETADVISOR_TEST_*` URLs and port) to free ones. The separate project name keeps the test database apart from your development data. Run the commands from the root of the repository. The variables only last for the current terminal session, so set them again in a new one.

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

`.test-secrets/` holds only throwaway values and is ignored by Git. The API, the stub and the database are reached at their defaults `http://127.0.0.1:5078/`, `http://127.0.0.1:8025/` and `127.0.0.1:5432`; `POCKETADVISOR_TEST_API_URL`, `POCKETADVISOR_TEST_EMAIL_STUB_URL`, `POCKETADVISOR_TEST_DB_HOST`, `POCKETADVISOR_TEST_DB_PORT` and `POCKETADVISOR_TEST_DB_NAME` override them. If a required variable is missing or the stack is not running, the tests fail with the reason; none is skipped, because a skipped test has not checked anything.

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

The pipeline is defined in `.github/workflows/ci.yml`. It runs for every pull request to `main` or `dev` and for every push to `main` or `dev`. `main` is the release branch and `dev` is the working branch. While a pull request from `dev` to `main` is open, a push to `dev` starts two runs on purpose: one checks the head of `dev`, the other the merge of `dev` into `main`. Every job only gets read access to the repository, except `publish` ([5.7](#57-publishing-and-attestations), `main` only), and no job uses repository secrets. Every action is pinned to a full commit SHA, with the version in a comment, and the checkout does not keep the token in the local Git configuration. Every job has a time limit, so a stuck step fails instead of running indefinitely. A new push to a pull request or to `dev` cancels the older run of the same pull request or branch, but runs on `main` are never cancelled, so every commit on `main` gets a full result.

The two badges at the top of this README show the result of the latest run for a push to `main` and to `dev`, with the branch name in the label. GitHub's own badge always shows the workflow name and cannot be labelled, so the badges are rendered by [shields.io](https://shields.io), which reads the status of the same runs. They only count push runs: a pull request run is about the merge of the pull request, not about the branch itself, and GitHub would otherwise also count the run of a pull request from `dev` under `dev`.

### 5.1 Jobs

```
backend-static      ─┐
backend-unit-tests  ─┤           ┌─ image-scan (pocketadvisor-api, pocketadvisor-web)
frontend-static     ─┤           │
frontend-unit-tests ─┤           ├─ integration-tests (load ─ start ─ smoke test ─ full suite)
dockerfile-lint     ─┼─ build ───┤
secret-scan         ─┤           └─ kind-deploy (dev + staging ─ version switch ─ rollback ─ pod replacement)
chart-lint          ─┤
gate-tests          ─┘
```

| Job | What it checks | Local equivalent |
|---|---|---|
| `backend-static` | Locked restore with the NuGet vulnerability audit, code style, and the build with the .NET analyzers. Every warning is an error. | [2.6](#26-static-checks) |
| `backend-unit-tests` | The business rules of the backend without a database: the request validators, the services, the error mapping of the controllers and the exception middleware. A run that finds no tests fails. | [2.7](#27-unit-tests) |
| `frontend-static` | Locked install, Prettier, ESLint and the audit of the production dependencies, on the Node.js version of `Frontend/.nvmrc`, which is the major version of `Frontend/Dockerfile`. | [3.4](#34-static-checks) |
| `frontend-unit-tests` | The services, the session interceptor, the route guards and the logic of the components, without a backend or a browser. A run that finds no tests fails. | [3.5](#35-unit-tests) |
| `dockerfile-lint` | Both Dockerfiles with the pinned hadolint image and `.hadolint.yaml`. | [4](#4-dockerfile-linting) |
| `secret-scan` | The checked-out files for committed secrets ([5.4](#54-secret-scan)). | `trivy fs --scanners secret --exit-code 1 .` |
| `chart-lint` | The Helm chart with the values of every environment: `helm lint` (including `values.schema.json`), the rendered manifests strictly against the Kubernetes 1.37 API schemas (kubeconform), negative controls that the schema must reject, and a Trivy misconfiguration scan of the chart. | [6.6](#66-checks) |
| `gate-tests` | The security gate itself, with synthetic reports ([5.3](#53-image-scan-and-security-gate)). | `python3 -m unittest discover -s .github/scripts -p 'test_*.py'` |
| `build` | Builds each image once, with the production Angular configuration, and saves it with checksums ([5.2](#52-build-once-scan-the-same-artifact)). | |
| `image-scan` | Inventory, vulnerability scan and security gate of the built archives, once per image. | |
| `kind-deploy` | Loads both built archives (after the same identity checks) into a Kind cluster created from `deploy/kind/cluster.yaml`, deploys them into the `dev` and `staging` environments with the scripts of section 6, and checks both from the runner through the port mappings, as a browser would. It then switches `dev` to another version and rolls it back, replaces the database pod and checks that the data is still there, and replaces the API pod. | [6](#6-kubernetes-kind-and-helm) |
| `integration-tests` | Loads the built API archive and checks that it is the recorded image, starts it with its database, the Resend stub and the exchange rate stub through `docker-compose.yml` and the test override, and waits until all of them report healthy. A smoke test then checks that the running container is that image and answers `GET /health` from outside. Only if it passes does the full integration suite run against it over HTTP. A run that finds no tests fails. | [2.8](#28-integration-tests) |

The first eight jobs check the source and run in parallel. The build only starts when all of them have passed, and the scan, the integration tests and the Kind deployment only start when the build has passed. Inside the integration test job, the smoke test runs first, so a broken image fails within seconds instead of after the whole suite. A job that was skipped because an earlier job failed has not checked anything, so a skipped job is not a passed one.

The test jobs keep their results for 14 days, also when the job fails, so a failing test can be read without running the pipeline again: `backend-unit-test-results-<commit>-<attempt>`, `frontend-unit-test-results-<commit>-<attempt>`, and `integration-test-results-<commit>-<attempt>`, which also holds the logs of the database, stub and API containers.

A green run means that the source passed the static checks, that the unit tests passed, that the images could be built, that the security gate passed for the built images, that the built API image passed the integration tests from its HTTP API down to PostgreSQL, and that both images can be deployed with the Helm chart, upgraded and rolled back. The integration tests do not cover the frontend together with the backend, nor the delivery of real emails: CI has no Resend key, so the emails go to the stub, and the exchange rates come from a stub instead of the Frankfurter API.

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

The `secret-scan` job runs the Trivy secret scanner on the files of the checked-out commit and fails if it finds a secret, such as an API key or a private key. Trivy masks the matched values in its output, so the log does not repeat them. The encrypted `secrets.bin` is not a finding; `secrets.key` and `.env` must never be committed (see [2.2](#22-obtain-the-key-file-existing-store)).

The scan only covers the current files, not the Git history. If a real secret is ever found, first revoke or rotate it at the service that issued it, then remove it from the repository. Deleting it in a new commit, or even rewriting the history, does not invalidate a secret that was already pushed.

### 5.5 Dependency updates

`.github/dependabot.yml` makes Dependabot check every day at 06:00 (Budapest time) and open a pull request for new versions of the pinned GitHub Actions, the NuGet and npm packages, the base images of the two Dockerfiles and the database image in `docker-compose.yml`. Related packages are grouped, for example Angular together with angular-eslint. Dependabot reads this file from the default branch (`main`), so it only takes effect once the file is on `main`. Its pull requests target `dev`, the working branch, so the updates reach `main` together with the rest of the work. These pull requests go through the same pipeline and review as any other change.

### 5.6 Required checks

The workflow reports the results, but by itself it does not stop a pull request from being merged. The checks are made mandatory by a ruleset in the repository settings on GitHub, which applies to both `main` and `dev`. The ruleset requires a pull request for every change to these branches, and it only allows the merge once the following status checks have passed: `Backend static checks`, `Backend unit tests`, `Frontend static checks`, `Frontend unit tests`, `Dockerfile lint`, `Secret scan`, `Helm chart checks`, `Security gate unit tests`, `Build images`, `Image scan (pocketadvisor-api)`, `Image scan (pocketadvisor-web)`, `Integration tests` and `Kind deployment`.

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

## 6. Kubernetes (Kind and Helm)

Besides Docker Compose, the application can run in a local Kubernetes cluster, installed with a Helm chart. Each environment is a separate Helm release in its own namespace, with its own database, Secrets, configuration and ports, and it pins the version it runs in Git.

| Path | Content |
|---|---|
| `deploy/kind/cluster.yaml` | The Kind cluster: one node, with the node image pinned by digest, and the port mappings of the environments on `127.0.0.1`. |
| `deploy/charts/pocketadvisor/` | The chart: the API and web Deployments, the PostgreSQL StatefulSet with its persistent volume, the Services, a NetworkPolicy and a `helm test` smoke test. `values.yaml` holds the defaults, `values.schema.json` validates every value before rendering. |
| `deploy/environments/<name>/values.yaml` | What differs per environment: the image version, the ASP.NET Core environment, the addresses and the ports. |
| `deploy/scripts/` | `load-images.sh`, `create-secrets.sh` and `deploy.sh`, used the same way locally and in CI. Every command names the `kind-pocketadvisor` context explicitly, so the scripts never act on another cluster. |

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

The cluster is a single node inside Docker. It shows how the deployment, the probes, the rollouts and the persistent volume behave, but three pods on one node still depend on that one machine, so it proves nothing about surviving a node failure.

### 6.2 Build and load the images

The node of a Kind cluster has its own image store, separate from Docker's, so the images are built locally and then loaded into it. `docker compose build` tags them with `APP_VERSION` of `.env`, and that has to be the version the environment pins (`image.tag` in its values file, `0.4.0` at the moment). With `APP_VERSION=0.4.0` in `.env`:

```bash
docker compose build api web
bash deploy/scripts/load-images.sh        # the version defaults to APP_VERSION of .env
```

The environments use `pullPolicy: Never` for these local images, so an image that was not loaded fails with `ErrImageNeverPull` instead of a pull attempt from Docker Hub. The web image takes its API URL from the environment at start-up ([3.3](#33-run-the-frontend-in-docker-alternative-to-32)), so the same two images serve both environments. To run the images that CI published instead, set `api.image.repository`/`web.image.repository` to `ghcr.io/codecameleon/pocketadvisor/pocketadvisor-api`/`-web`, the version to the commit SHA (or `digest` to the published digest), `pullPolicy` to `IfNotPresent`, and, while the packages are private, `imagePullSecrets` to a `docker-registry` Secret with a token that can read them.

### 6.3 Create the Secrets

The chart refers to two Secrets by name and never contains secret values. They are created per environment, out of band:

```bash
bash deploy/scripts/create-secrets.sh dev
bash deploy/scripts/create-secrets.sh staging
```

- `pocketadvisor-database`: the database username and password. By default they are read from `POSTGRES_USER` and `POSTGRES_PASSWORD` of `.env`, and they must match the credentials in the SecureStore.
- `pocketadvisor-secure-store`: `secrets.bin` and `secrets.key` of the backend ([2.2](#22-obtain-the-key-file-existing-store) / [2.3](#23-create-your-own-store-independent-setup-only)), or other files given in `SECURE_STORE` and `SECURE_KEY`.

For real isolation, give each environment its own store and credentials. `GENERATE_SECURE_STORE=1` creates a throwaway store with random token secrets for the given `POSTGRES_USER`/`POSTGRES_PASSWORD` (this is what CI does), but its Resend key is a placeholder, so that environment cannot send emails. The manifests are piped to `kubectl` on stdin, so the values never appear on a command line or in a temporary file. A running pod does not see a changed Secret: run `kubectl --context kind-pocketadvisor -n pocketadvisor-<env> rollout restart deployment/pocketadvisor-api` afterwards.

### 6.4 Deploy an environment

```bash
bash deploy/scripts/deploy.sh dev
bash deploy/scripts/deploy.sh staging
```

`deploy.sh` uses the same inputs (the chart, the environment's values file and any extra arguments) for every step, so what is checked is exactly what gets installed:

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

The version an environment runs is `image.tag` in its values file. A new version is built and loaded as in 6.2, then the line is changed and the environment deployed again:

```bash
# deploy/environments/dev/values.yaml: image.tag: "0.5.0"
bash deploy/scripts/deploy.sh dev
helm history pocketadvisor --kube-context kind-pocketadvisor -n pocketadvisor-dev
```

`--set image.tag=0.5.0` on the `deploy.sh` command line does the same for a one-off test, but it is not kept in Git, so the next deployment from the values file switches back. Promotion to staging is the same one-line change in `deploy/environments/staging/values.yaml`, to a version that already ran in dev: the image is not rebuilt, the same artifact moves on.

The rolling update starts the new pod first and removes the old one only when the new one is ready (`maxSurge: 1`, `maxUnavailable: 0`), so a version that never becomes ready leaves the old one serving, and `helm upgrade --wait` fails after the timeout. A failed release is not rolled back automatically, a person decides between a rollback and a fix:

```bash
helm history pocketadvisor --kube-context kind-pocketadvisor -n pocketadvisor-dev
helm rollback pocketadvisor <revision> --kube-context kind-pocketadvisor -n pocketadvisor-dev --wait
kubectl --context kind-pocketadvisor -n pocketadvisor-dev rollout status deployment/pocketadvisor-api
```

The `APP VERSION` column of `helm history` is only the `appVersion` metadata of the chart, so it stays `0.4.0` whatever image a revision runs. What actually runs is the image of the Deployments, which `deploy.sh` prints at the end:

```bash
kubectl --context kind-pocketadvisor -n pocketadvisor-dev get deployments \
  -o custom-columns='DEPLOYMENT:.metadata.name,IMAGE:.spec.template.spec.containers[0].image'
```

A rollback creates a new revision with the objects of the earlier one. Afterwards, change the values file in Git as well, otherwise the next `deploy.sh` brings the faulty version back. A rollback does not touch the database: the migrations a newer API version applied stay applied, so rolling back across a migration is only safe if the migration is backward compatible.

### 6.6 Checks

The same checks as the `chart-lint` CI job, without a cluster:

```bash
helm lint deploy/charts/pocketadvisor --values deploy/environments/dev/values.yaml
helm template pocketadvisor deploy/charts/pocketadvisor --namespace pocketadvisor-dev \
  --values deploy/environments/dev/values.yaml | kubeconform -strict -summary -kubernetes-version 1.37.0
trivy config --severity HIGH,CRITICAL deploy/charts/pocketadvisor
```

The `kind-deploy` CI job runs the whole of this section on the built images: it deploys `dev` and `staging`, switches `dev` to another version and rolls it back, deletes the database pod and checks that the data survived on the persistent volume, and deletes the API pod and checks that it is replaced.

### 6.7 Data and clean-up

The database is a StatefulSet whose volume claim (`data-pocketadvisor-db-0`) outlives the pod, a rollback and even `helm uninstall`, so the data survives all of them. It is only deleted with the namespace or the cluster:

```bash
helm uninstall pocketadvisor --kube-context kind-pocketadvisor -n pocketadvisor-dev   # keeps the data
kubectl --context kind-pocketadvisor delete namespace pocketadvisor-dev               # deletes the data and the Secrets
kind delete cluster --name pocketadvisor                                              # deletes everything
```

The persistent volume of Kind is a directory inside the node container, not a backup. A backup of the database is not part of this setup yet.
