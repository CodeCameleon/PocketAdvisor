# Backend Integration Tests Against the Built Image, Resend Stub and CI Job

**Date:** 2026-12-05

---

## Turn 1

### User Prompt

> I want you to create the integration tests for the backend on a new feature branch.

### Assistant Thinking

Explored `Backend/`: .NET 11, NUnit + Moq unit tests, central package management, lock files in locked mode in CI,
analyzers with warnings as errors. Read `Program.cs` (SecureStore secrets loaded first, migrations at startup, rate
limiter partitioned by remote IP, JWT bearer, CORS), every controller, the services, the DbContext (Restrict foreign
keys on transactions), the existing CI workflow and README sections 2.7 and 5. README 5.2 states that "the scan and,
later, the integration tests have to look at exactly these archives".

The sandbox could not reach NuGet or the .NET download servers, so nothing could be compiled or run; told the user
early. Found the main design conflict: the image sends real emails through Resend, so against the built image with a
dummy key registration and forgot-password would return 500 and no tokens could be read. Asked the user which setup to
build; they chose "Both": an in-process suite (WebApplicationFactory + real PostgreSQL, recording email client, a
startup filter giving each test client its own IP) and a small smoke suite against the built image.

Created `feature/backend-integration-tests` from `dev`. Wrote `PocketAdvisor.IntegrationTests` (two NUnit categories),
a CI job `backend-integration-tests` with a PostgreSQL service container, an `api-smoke-tests` job after `build`
(verifies and loads the archive, throwaway SecureStore via a file-based C# script, Compose override), and README/
DOCUMENTATION updates. While reading, found two issues left untested on purpose: deleting an account or item that a
transaction uses returns 500 (Restrict FK), and forgot-password / registration reveal whether an email exists.

### Assistant Response

I've created the integration tests on a new branch, `feature/backend-integration-tests`, off `dev`, but none of it has
been compiled or run yet. This sandbox can't reach NuGet or the .NET downloads, so I checked everything by reading it
against your analyzer and `.editorconfig` settings. Nothing is committed, per the project rules.

**What's there.** The new `PocketAdvisor.IntegrationTests` project holds two suites, separated by NUnit category:
- **Integration (44 tests):** these run the real app in the test process against real PostgreSQL. Each run creates its
  own database, applies the migrations, and drops the database at the end. A fake email client stands in for Resend,
  and each test client gets its own IP address. Coverage: migrations, the user and session flows, rate limiting, and
  every controller, including ownership checks and the merge of personal categories into a new global one.
- **Smoke (6 tests):** plain HTTP checks against a running API: `/health`, 401 for anonymous and forged tokens, Swagger
  hidden outside Development, and validation problems for bad requests.

**CI (`ci.yml`):** a new `backend-integration-tests` job next to the unit tests, with a throwaway Postgres container;
a new `api-smoke-tests` job after `build` that verifies and loads the archive, starts it through Compose with a
throwaway secrets store, and runs the smoke tests; the unit-test job now targets the unit test project only.

**Before you push:** run `dotnet restore` in `Backend/` and commit the new lock file, run both suites locally, and add
the two new checks to the GitHub ruleset.

**Problems I found but didn't write tests for:** deleting a used account or item returns 500, and forgot-password /
registration let anyone discover which emails are registered.

---

## Turn 2

### User Prompt

> I'm not sure if you did this part correctly. Shouldn't ALL the integration tests run AFTER the CI builds the images?
> And I don't realy see the need for the 2 separate categories. Not to mention the intent of a smoke this is to quickly
> fail the build (or the CI in this case), yet it is in the last step.

### Assistant Thinking

Checked the course notes (4. gyakorlat): the pipeline example puts `integration` after `build`, and an integration test
has to examine the delivered package when the claim is about it. Agreed on all three points. The remaining open
problems were email (Resend) and the shared rate-limit partition, since every request from the runner comes from one
IP. Proposed raising the limit through an environment variable in the Compose override, and asked the user to choose
how to handle email.

### Assistant Response

You're right on the main points.

**Integration tests after the build.** Your course notes put `integration` after `build`, and say an integration test
should check the package that's actually delivered. README 5.2 says the same thing. My main suite builds the app from
source inside the test process, so a green run says nothing about the image that ships.

**Smoke tests.** A smoke test is only useful as the first, quick check of the built image. The right order, in one job
after `build`, is: start the image with its database → wait for it to be ready → run the smoke test → run the full
integration tests on the same container, only if the smoke test passed.

**Two categories.** Once everything runs against the container, the split goes away: the smoke test becomes a short
step (`/health` + image check), everything else one suite.

**What still needs solving:**
- **Email:** with no Resend key in CI, registration and forgot-password return 500, and tests can't get tokens.
- **Rate limiting:** solved by raising the limit through an environment variable in the CI Compose override.

The decision I need from you:
1. **Make the Resend API address configurable (recommended)** — a `Resend:ApiUrl` setting pointing at a small stub
   mail server in CI; the tests read the tokens from the stub.
2. **No app change** — create and verify users directly in the database; successful registration and forgot-password
   would then not be tested.

---

## Turn 3

### User Prompt

> Let's go with option 1

### Assistant Thinking

Inspected `Resend.dll` from the user's build output to confirm that `ResendClientOptions` has a string `ApiUrl`
property. Added an optional `Resend:ApiUrl` setting (`ConfigurationExtensions.GetResendApiUrl`, validated as an absolute
HTTP(S) URL) passed to `AddResendClient`, with unit tests. Wrote `.github/integration-tests/resend_stub.py` (standard
library only, handles chunked bodies) and tested it locally with curl; wrote a Compose override and validated the
merge with `docker compose config`. Deleted the in-process infrastructure (WebApplicationFactory, startup filter,
recording client, categories, smoke folder), moved fixtures to `Api/`, and added `TestSettings`, `TestDatabase` and
`EmailStub`. Rewrote the rate-limit test to use up the raised limit and wait for recovery. Replaced the two CI jobs
with one `integration-tests` job after `build`; removed Mvc.Testing and SecureStore from the test project.

### Assistant Response

All the integration tests now run against the image the CI builds, as one suite with no categories. The smoke test
runs first, so a broken image fails before the full suite starts. Nothing has been compiled or run yet.

**New CI order.** One `integration-tests` job now runs after `build`, next to the image scan:
1. Check the API archive against the checksum and image ID the build recorded, then load it.
2. Start the API, its database and the Resend stub through `docker-compose.yml` plus an override; wait until healthy.
3. **Smoke test:** the running container is exactly the built image, and `/health` answers "Healthy" from outside.
4. Run the full suite over HTTP, keep the results and container logs, shut everything down.

**Option 1, as agreed:**
- **App change:** optional `Resend:ApiUrl`, read in `Program.cs` and passed to `AddResendClient`; unit tests in
  `ConfigurationExtensionsTests`.
- **Stub:** `.github/integration-tests/resend_stub.py` records the emails; the tests follow the links like a user.
- **Override:** `.github/integration-tests/compose.yml` changes only settings: throwaway secrets, stub address, higher
  login rate limit.

**Before you push:** run `dotnet restore` and commit the updated `packages.lock.json`, run the suite locally (README
2.8), and replace the two old required checks with `Integration tests` in the ruleset.

---

## Turn 4

### User Prompt

> Would it be better to move the create-test-secure-store.cs file to the integration-tests folder or inside the
> IntegrationTests project?

### Assistant Response

Move it to `.github/integration-tests/`. Don't put it inside the IntegrationTests project.

**Why `.github/integration-tests/`:** it belongs with `compose.yml` and `resend_stub.py` as part of the test environment;
`.github/scripts/` holds the pipeline's general tools.

**Why not the IntegrationTests project:**
- It runs before the tests, as a setup step.
- The project would compile it: a second set of top-level statements and the `#:package` line would break the build.
- Under `Backend/`, `Directory.Build.props` and central package management would apply to it.

Moving it means updating the path in `ci.yml`, README 2.8, the solution's Scripts folder, the comment in `compose.yml`
and the usage line inside the script. Should I make the move?

---

## Turn 5

### User Prompt

> Yes, please do

### Assistant Thinking

Moved the file and updated every reference. A second solution folder was created by mistake; the user had already
added an "Integration Tests" solution folder, so the duplicate was removed and the script added to the existing one.

### Assistant Response

I moved `create-test-secure-store.cs` to `.github/integration-tests/`, so it now sits with `compose.yml` and
`resend_stub.py`, and all references point to the new path: `ci.yml`, README 2.8, the comment in `compose.yml`, the
usage line in the script, and `PocketAdvisor.sln` (now in your existing "Integration Tests" solution folder). Your Rider
`workspace.xml` still mentions the old path; Rider will update it.

---

## Turn 6

### User Prompt

> Captured variable is disposed in the outer scope
> SessionTests:40
> Can you fix this for me?

### Assistant Response

I fixed the warning in `SessionTests.cs` at line 40. The query captured the whole disposable `user` just to read its
email address; it now captures a local copy:

```csharp
using TestUser user = await TestApi.CreateUserAsync();
string email = user.Email;
Guid userId = await TestDatabase.QueryAsync(context =>
    context.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync()
);
```

The query finishes before `user` is disposed, so it wasn't a real bug. No other database query captures a `TestUser`.

---

## Turn 7

### User Prompt

> I want you to update the README so there is a local version for PowerShell (in the integration tests).

### Assistant Response

I added a PowerShell version of the local commands to README 2.8, under the Bash one:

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

It uses `;` in `COMPOSE_FILE` (Docker Compose on Windows), is written for PowerShell 7, and the README notes how to
clear `COMPOSE_FILE` and `COMPOSE_PROJECT_NAME` afterwards and that the variables only last for the session.

---

## Turn 8

### User Prompt

> [Attached the PowerShell output of the local run: the secure store was created, the image built, then
> `docker compose up` failed with "dependency failed to start: container pocketadvisor-tests-db-1 is unhealthy".]

### Assistant Thinking

The database container exited within about 2 seconds. Found that Dependabot had bumped `postgres:17-alpine` to
`postgres:19-alpine` (commit `747efe5`) without changing the volume mount. Confirmed with a web search that from
PostgreSQL 18 the official image stores data in a version-specific folder and refuses to start with a mount at
`/var/lib/postgresql/data`; the recommended mount is `/var/lib/postgresql`.

### Assistant Response

The database container crashed, not the tests. Dependabot bumped the image to `postgres:19-alpine` but left the volume
at `/var/lib/postgresql/data`; from version 18 the image won't start with a mount there. The bug was already on `dev`.

- **`docker-compose.yml`:** the `db_data` volume now mounts at `/var/lib/postgresql`, with a comment.
- **README 1.2:** a note that the database is PostgreSQL 19 and an old 17 volume must be recreated with
  `docker compose down -v`.
- **`DOCUMENTATION.md`:** PostgreSQL 17 → 19.

To try again in the same window:

```powershell
docker compose down -v
docker compose up -d --build --wait api
```

The `NU1900` warning is unrelated: a NuGet source in your user-level config can't be reached.

---

## Turn 9

### User Prompt

> [Attached the test output: 45 tests, 20 failed. One 500 on `POST /api/categories/global` in
> `ANewGlobalCategoryAbsorbsThePersonalCategoriesOfTheSameNameWithTheirTransactions`; the other 19 were 429 Too Many
> Requests in the fixtures that ran after `RateLimitingTests`.]

### Assistant Thinking

The 429s all came after `RateLimitingTests`: the recovery check passed as soon as one request was accepted, but the
sliding window expires segment by segment, so most of the 500 requests were still counted. The 500: the category merge
reads transactions without tracking and attaches them with `Update`, so EF Core doesn't know they pointed to the
personal category and may delete it first; the Restrict foreign key rejects that. Didn't confirm from the API log.

### Assistant Response

Two separate problems: one real bug in the app, and one mistake in my rate-limit test.

**1. The 500 was a real bug.** When an admin creates or renames a global category, the service moves transactions out
of same-named personal categories and deletes those categories. EF Core could send the delete before the update, which
the database blocks. In `CategoryService.cs` (both places), the moved transactions are now saved before the personal
category is deleted, in the same database transaction. If it still fails, `docker compose logs api` shows the error.

**2. My rate-limit test broke the tests after it.** The window is split into segments that expire one at a time, so
one accepted request doesn't mean the limit is gone. The test now waits one and a half windows (15 seconds in CI)
before checking; if it fails earlier, its TearDown waits instead.

Rebuild the image before running again:

```powershell
docker compose up -d --build --wait api
Push-Location Backend
dotnet test PocketAdvisor.IntegrationTests/PocketAdvisor.IntegrationTests.csproj -c Release -- RunConfiguration.TreatNoTestsAsError=true
Pop-Location
```

---

## Turn 10

### User Prompt

> [Attached the GitHub Actions log of the Integration tests job.] The Integrations test part failed on GitHub

### Assistant Thinking

The archive checks passed; the step failed comparing `docker image inspect .Id` (`sha256:ee07…`) with the recorded
config digest (`sha256:408e…`). The runner image is Ubuntu 26.04, whose Docker apparently uses the containerd image
store, where `.Id` is the manifest digest. Replaced the ID comparison with a content comparison (layer diff IDs from the
archive's config vs `RootFS.Layers` of the loaded tag) and made the smoke test compare the running container with the
ID Docker reported after loading.

### Assistant Response

The job failed at my own image check, not because of the image. The newer Docker on the runner reports a different kind
of ID (the manifest digest instead of the config digest), so the two IDs could never match.

- **Before loading** (unchanged): the archive must match `SHA256SUMS` and hold the recorded image.
- **After loading:** the loaded tag must have exactly the same layers as the image configuration inside the archive.
- **Smoke test:** the running container must use exactly the ID Docker reported right after loading.

The log now prints both IDs. I also updated README 5.2. Commit and push; if the load step fails, send me the expected
and loaded layers from the log.

---

## Turn 11

### User Prompt

> Export

### Assistant Response

Exported to `Prompts/backend-integration-tests.md`.
