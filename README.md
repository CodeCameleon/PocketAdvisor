# PocketAdvisor

[![CI on main](https://img.shields.io/github/actions/workflow/status/CodeCameleon/PocketAdvisor/ci.yml?branch=main&event=push&label=CI%20%C2%B7%20main&logo=github)](https://github.com/CodeCameleon/PocketAdvisor/actions/workflows/ci.yml?query=branch%3Amain+event%3Apush)
[![CI on dev](https://img.shields.io/github/actions/workflow/status/CodeCameleon/PocketAdvisor/ci.yml?branch=dev&event=push&label=CI%20%C2%B7%20dev&logo=github)](https://github.com/CodeCameleon/PocketAdvisor/actions/workflows/ci.yml?query=branch%3Adev+event%3Apush)

A personal finance management web app for tracking income, expenses, and transfers across multiple accounts.

## Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download)
- [Node.js 26 and npm 11+](https://nodejs.org) (the version is in `Frontend/.nvmrc`, so `nvm use` or `fnm use` in `Frontend/` picks it)
- [Docker Desktop](https://www.docker.com/products/docker-desktop) (for the database and, optionally, the containerized backend and frontend)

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
| `API_PORT` | `5078` | Host port of the API, published on `127.0.0.1` only (the container listens on `8080`). If you change it, update `apiUrl` in `Frontend/src/environments/environment.ts` as well. |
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
dotnet test -c Release -- RunConfiguration.TreatNoTestsAsError=true
```

`TreatNoTestsAsError` makes the run fail if no test is found, because a run without tests proves nothing. Check the number of tests in the summary as well: a passing run with far fewer tests than expected means that tests were not discovered.

| Folder | What it tests |
|---|---|
| `Entities`, `Enums` | The `Quantity` value object and the unit and currency extensions: unit conversion, comparison and equality across units. |
| `Requests` | Every request validator, with normal, boundary and invalid values (for example names of 100 and 101 characters, tokens of 43, 44 and 45 characters). |
| `Services` | The business rules of the services: ownership checks between users, name uniqueness, the merging of personal categories into a global one, the transaction rules, and the whole token lifecycle of registration, email verification, login, refresh, logout and password reset. |
| `Web` | The mapping of service errors to HTTP status codes in `BaseController`, and that `ExceptionHandlingMiddleware` hides exception details outside Development. |

The services are tested without a database. `Fakes/` holds in-memory repositories that evaluate the same predicates as the real ones, and a transaction manager that records whether a service began, saved and committed a transaction. Validators, the password hasher and the token handling are the real implementations; only the email client is mocked. These tests therefore do not cover the database itself: the EF Core mapping, the unique indexes, the delete behaviours and the SQL translation of the queries are left to the integration tests.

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

The API base URL comes from the environment files in `src/environments/`. `environment.ts` targets the local backend (`http://localhost:5078/api`) and is used by the development configuration (`npm start`). The production configuration (`npm run build`) replaces it with `environment.prod.ts` (`fileReplacements` in `angular.json`), which targets `https://api.pocketadvisor.codecameleon.com/api`.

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
| `ANGULAR_CONFIGURATION` | `production` | The Angular build configuration, which selects the environment file and therefore the API URL compiled into the bundle. `.env.example` sets `development`, which targets the local API (`environment.ts`); `production` targets the production API (`environment.prod.ts`). The Content-Security-Policy of the container follows the same environment file, so it always allows exactly the API the bundle calls. Changing it requires a rebuild (`--build`). |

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

The pipeline is defined in `.github/workflows/ci.yml`. It runs for every pull request to `main` or `dev` and for every push to `main` or `dev`. `main` is the release branch and `dev` is the working branch. While a pull request from `dev` to `main` is open, a push to `dev` starts two runs on purpose: one checks the head of `dev`, the other the merge of `dev` into `main`. Every job only gets read access to the repository and no job uses secrets. Every action is pinned to a full commit SHA, with the version in a comment, and the checkout does not keep the token in the local Git configuration. Every job has a time limit, so a stuck step fails instead of running indefinitely. A new push to a pull request or to `dev` cancels the older run of the same pull request or branch, but runs on `main` are never cancelled, so every commit on `main` gets a full result.

The two badges at the top of this README show the result of the latest run for a push to `main` and to `dev`, with the branch name in the label. GitHub's own badge always shows the workflow name and cannot be labelled, so the badges are rendered by [shields.io](https://shields.io), which reads the status of the same runs. They only count push runs: a pull request run is about the merge of the pull request, not about the branch itself, and GitHub would otherwise also count the run of a pull request from `dev` under `dev`.

### 5.1 Jobs

```
backend-static      ─┐
backend-unit-tests  ─┤
frontend-static     ─┤
frontend-unit-tests ─┼─ build ─ image-scan (pocketadvisor-api, pocketadvisor-web)
dockerfile-lint     ─┤
secret-scan         ─┤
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
| `gate-tests` | The security gate itself, with synthetic reports ([5.3](#53-image-scan-and-security-gate)). | `python3 -m unittest discover -s .github/scripts -p 'test_*.py'` |
| `build` | Builds each image once, with the production Angular configuration, and saves it with checksums ([5.2](#52-build-once-scan-the-same-artifact)). | |
| `image-scan` | Inventory, vulnerability scan and security gate of the built archives, once per image. | |

The first six jobs check the source and run in parallel. The build only starts when all of them have passed, and the scan only starts when the build has passed. A job that was skipped because an earlier job failed has not checked anything, so a skipped job is not a passed one.

The `backend-unit-tests` and `frontend-unit-tests` jobs keep the test results as the `backend-unit-test-results-<commit>` and `frontend-unit-test-results-<commit>` artifacts for 14 days, also when the job fails, so a failing test can be read without running the pipeline again.

The pipeline has no integration test job yet, because there are no integration tests to run: a test job that finds no tests proves nothing. It will be added together with the first integration tests. Until then, a green run means that the source passed the static checks, that the backend unit tests passed, that the images could be built, and that the security gate passed for the built images. The unit tests check the business rules of the backend in isolation; they say nothing about the database, the HTTP pipeline or the frontend.

### 5.2 Build once, scan the same artifact

The `build` job builds the API and the web image once, with the commit SHA as `APP_VERSION`. For a pull request this commit is the merge of the pull request into its target branch that GitHub creates for the run, so the merged state is what gets checked. `build-info.json` records it together with the head commit of the pull request.

Both images are saved with `docker image save` and uploaded as the `candidate-images-<commit>` artifact for 7 days, together with:

- `SHA256SUMS`, the SHA-256 of each archive,
- `build-info.json`, with the commit, the pull request head, the ref, the event, the run, the tags and the image ID of each image.

The `image-scan` job downloads this artifact instead of building again. It checks the archives against `SHA256SUMS`, reads the image ID from the archive itself (`.github/scripts/image-config-digest.sh`, which also hashes the image configuration again), and stops if it differs from the ID that the build recorded. The security gate then checks that the report is about that same image ID. A rebuild could produce a different image, so the scan and, later, the integration tests have to look at exactly these archives.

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

The workflow reports the results, but by itself it does not stop a pull request from being merged. The checks are made mandatory by a ruleset in the repository settings on GitHub, which applies to both `main` and `dev`. The ruleset requires a pull request for every change to these branches, and it only allows the merge once the following status checks have passed: `Backend static checks`, `Backend unit tests`, `Frontend static checks`, `Frontend unit tests`, `Dockerfile lint`, `Secret scan`, `Security gate unit tests`, `Build images`, `Image scan (pocketadvisor-api)` and `Image scan (pocketadvisor-web)`.
