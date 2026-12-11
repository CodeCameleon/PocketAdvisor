# Exchange Rate Background Worker Implementation

**Date:** 2026-12-11

---

## Turn 1

### User Prompt

> I want to you to fix the last audit finding, but at the same time do the background worker requirement. I want you to add an external API call to get the exchange rate and store it in the database. Do you think this will work?

### Assistant Thinking

Explored the repository on the `dev` branch before answering:

- `Documentation/AUDIT.md` — the only open finding is "Cross-currency transfers not validated" (Medium). Its recommendation is to either reject cross-currency transfers with `400 Bad Request`, or convert them using a stored or fetched exchange rate.
- `TransactionService.CreateTransactionAsync` — only checks that the accounts exist (`ExistsAsync`), never compares their currencies.
- `Transaction` / `TransactionItem` — a transfer stores a single `TotalPrice` per item; there is no per-account amount and no rate.
- `AccountService` balance projection — adds the same `TotalPrice` sum to the destination that it subtracts from the source.
- `ECurrencyCode` — about 150 ISO 4217 currencies.
- `20260424134918_RemovedExchanges` — an `Exchanges` table (Base, Target, Date, Rate) existed earlier and was dropped.
- Integration test setup — the Resend API is replaced by a configurable URL and a Python stub in `.github/integration-tests/`, a pattern reusable for an exchange rate API.
- Searched the course notes for a "background worker" requirement; only the optional CloudTasks reference-app worker (2nd practice) was found.
- Web search on Frankfurter: free, no API key, ECB provider covers 47 currencies; ECB rates only change on banking days.

### Assistant Response

Yes, this can work, and the audit itself suggests it: it says to either reject cross-currency transfers or convert them using a stored or fetched rate. But fetching a rate and saving it to the database only covers about half the job. These are the problems I found in the code:

**1. The transaction model can't store a conversion yet.** A transfer only stores one `TotalPrice` per item. `AccountService` adds that same number to the destination account that it subtracts from the source. To convert, each transfer has to save the rate it used when it was created, for example an `ExchangeRate` column on `Transaction` that stays null when both accounts use the same currency. The balance query then multiplies cross-currency incoming transfers by that rate. If it converted with today's rate instead, past balances would change every day, which is wrong in a finance app.

**2. You still need the reject path.** `ECurrencyCode` has about 150 currencies. Frankfurter is free and needs no API key, but its ECB source covers 47 currencies. Frankfurter also pulls from many other central banks, but mixing sources makes the rates inconsistent. Also, rates only change on banking days; on weekends and holidays you get the last business day's rate. There will also be no rate at all before the worker's first run or during a long outage. So the full fix is: convert when a fresh enough rate exists, otherwise return a clear 400. That fixes the finding either way.

**3. Backdated transactions.** `OccurredAt` can be in the past. If the worker only saves rates from now on, you need a rule: use the latest rate at creation time (simple, just document it), or the rate for that date (needs a history backfill).

**4. CI.** The integration tests can't call the live API. You can reuse your Resend setup: put the API URL in config and point it at a small stub in the test compose file.

**5. Where the worker runs.** An in-process `BackgroundService` is the least work. But if the API ever runs with more than one replica on Kubernetes, every replica will fetch the rates. A separate worker, either its own container or a Kubernetes CronJob, matches the API/worker split in the course's reference app. The catch is that it's another image to build, scan and deploy. Either way, the health check must not depend on the external API. How old the stored rate is would make a good metric for your SLI/SLO grade.

Two smaller points:
- Your migration history shows you already dropped an `Exchanges` table in April. Bringing it back is fine, but say why in the docs.
- You usually use one branch per audit finding. I'd do two PRs: the rate worker first, then the cross-currency fix that uses it. That's also easier to show under "oversight of the AI-supported workflow".

Before I build anything, I need three answers:
1. **Where is the background worker requirement written down, and what exactly does it say?** It's not in the repo, and the course notes only mention a worker in the CloudTasks demo, which they call optional. A required separate component or queue changes the design.
2. **Should the worker run inside the API or in its own container/CronJob?**
3. **For backdated transactions, should I use the latest rate or the rate on `OccurredAt`?**

---

## Turn 2

### User Prompt

> [Screenshot of the course slide "Egyéni projektmunka: érdemi, de egy főre méretezett" — mandatory system boundary: user or API entry point; persistent state; background work, scheduling or external integration; at least 3 user flows including an error flow; automated tests and reproducible operation. Individual, 60 points, minimum 30. Final submission: 2026-12-13 23:59.]
>
> This is it

### Assistant Thinking

The slide only requires one of "background work, scheduling or external integration"; the plan covers all three, and no separate component is required. With the deadline on December 13, asked three quick choices with recommended defaults:

- Worker location → **Inside the API** (chosen)
- Rate for backdated transactions → **Rate on OccurredAt**, nearest earlier stored rate up to 7 days old, otherwise 400; 30-day backfill (chosen)
- Branches → **Two branches**: `feature/exchange-rate-worker`, then `fix/cross-currency-transfers` (chosen)

Further exploration: `PocketAdvisorDbContext`, DI extensions, `ResendEmailClient` and options classes (`IBaseOptions` + data annotations + `ValidateOnStart`), `Program.cs`, `ConfigurationExtensions`, `BaseRepository`, `TransactionManager` (commit saves changes), `BaseService` error helpers, the unit test fakes (`InMemoryRepository`, `FakeTransactionManager`), integration test infrastructure (`TestDatabase`, `TestSettings`, `ApplicationTests`), the integration Compose override and `resend_stub.py`, `ci.yml`, `Directory.Build.props` (`TreatWarningsAsErrors`, Recommended analyzers, lock files).

Confirmed the Frankfurter v1 endpoints (`/v1/latest`, `/v1/{date}`, `/v1/{start}..` open-ended time series, `base` parameter); v1 is deprecated in favour of v2 but available indefinitely. Neither the workspace nor the user's machine has the .NET SDK, and NuGet and Frankfurter are blocked, so nothing could be built, run or migrated. Created branch `feature/exchange-rate-worker` from `dev`.

Implemented the worker branch:
- `ExchangeRate` entity (composite key Base + Target + Date, `Rate` precision 18,6), `DbSet` and key configuration.
- `IExchangeRateRepository` / `ExchangeRateRepository`, registered in DI.
- `ExchangeRatesOptions` (`ApiUrl`, `BackfillDays`, `MaxRateAgeDays`, `RefreshIntervalHours`, `TimeoutSeconds`) and the `ExchangeRates` section in both appsettings files.
- `IExchangeRateClient` / `FrankfurterExchangeRateClient` — typed `HttpClient`, parses the open-ended time series with `JsonDocument`, skips unsupported currencies, throws `InvalidDataException` on malformed responses.
- `IExchangeRateService` / `ExchangeRateService` — fetches the backfill window, stores only missing rows in one transaction, warns when the newest rate is stale; `TimeProvider` injected.
- `ExchangeRateWorker` (`BackgroundService`, `PeriodicTimer`, scope per run, failures logged) registered in `Program.cs`.
- Unit tests: `ExchangeRateServiceTests`, `FrankfurterExchangeRateClientTests`, with `FakeExchangeRateRepository`, `FakeExchangeRateClient`, `FakeTimeProvider`, `FakeHttpMessageHandler`.
- `.github/integration-tests/exchange_rate_stub.py` — fixed euro rates (400 HUF, 1.25 USD, 0.8 GBP) for weekdays; smoke-tested locally with Python.

A request to delete the `__pycache__` folder created by the stub smoke test was declined, so work stopped there.

### Assistant Response

(Sent during the work) One limitation before I go further: neither this workspace nor the shell on your PC has the .NET SDK, and NuGet and the Frankfurter API are blocked from here. So I'll write the code and the tests, but I can't build or run them, and I can't generate the EF migrations. I'll give you the exact `dotnet ef migrations add` commands so EF creates the migrations, and a short checklist to build and test locally.

The deletion request was declined, so I've stopped there. Nothing else has been touched since.

**Where things stand:** I'm on a new branch, `feature/exchange-rate-worker`, made from `dev`. Nothing is committed. Nothing has been built or tested yet: there's no .NET SDK or NuGet access from here. The worker part is mostly written:

- **Storage:** an `ExchangeRate` entity with a composite key of base currency, target currency and date, plus a `DbSet` and a repository for it.
- **Settings:** a new `ExchangeRates` options section (API URL, number of days to backfill, maximum rate age, refresh interval, timeout), validated at startup and added to both appsettings files.
- **Client:** `FrankfurterExchangeRateClient`, a typed `HttpClient` that calls the Frankfurter v1 time series. It skips currencies that `ECurrencyCode` doesn't have and throws `InvalidDataException` on a malformed response.
- **Service:** `ExchangeRateService.UpdateExchangeRatesAsync` fetches the last 30 days and stores only the rows that are missing. Running it again is safe. It logs a warning when the newest rate is more than 7 days old.
- **Worker:** `ExchangeRateWorker`, a `BackgroundService` registered in `Program.cs`. It runs once at startup, then every 6 hours. A failed run is logged and never stops the API.
- **Unit tests:** for the service and the client, with fakes for the repository, the client, the time provider and the HTTP handler.
- **Test stub:** `.github/integration-tests/exchange_rate_stub.py`, which serves fixed rates (1 EUR = 400 HUF, 1.25 USD, 0.8 GBP). I ran it locally and it answered correctly.

**Why I asked to delete:** that local run left a stray `.github/integration-tests/__pycache__/` folder behind, and it isn't in `.gitignore`. You can delete it yourself, or I can add `__pycache__/` to `.gitignore`.

**Still to do on this branch:**
- The `dotnet ef migrations add AddExchangeRates` command, which you'll need to run
- The stub service in the integration test Compose override and in `ci.yml`
- One integration test that waits until the worker has stored the stub's rates
- Docs

After that I'll stop so you can build, test and commit, and then do the cross-currency fix on its own branch.

How do you want the `__pycache__` folder handled, and should I carry on with the rest?

---

## Turn 3

### User Prompt

> Use concrete types when possible for improved performance
> FrankfurterExchangeRateClient:167
> Please fix this.

### Assistant Thinking

Line 167 is the private `ParseExchangeRates` helper — analyzer CA1859. Checked the other new interface-typed locals; they come from interface methods or flow into `Task.FromResult`, so they should not be flagged.

### Assistant Response

I fixed it. Line 167 is the private `ParseExchangeRates` helper. The CA1859 warning was its return type: it declared `IReadOnlyList<ExchangeRate>` but always returned the concrete type that `List<T>.AsReadOnly()` produces.

- **Change:** the method now returns `ReadOnlyCollection<ExchangeRate>`, and I added `using System.Collections.ObjectModel;`.
- **Public method unchanged:** `GetExchangeRatesAsync` still returns `IReadOnlyList<ExchangeRate>`, which the `IExchangeRateClient` interface requires.

I also checked the rest of the new code for the same issue. The other interface-typed locals, such as the fake client's `rates` and the service's `fetched`, either get their type from an interface method or go straight into `Task.FromResult`, so CA1859 shouldn't flag them. I still can't build here, so please let me know if your build reports more warnings.

The `__pycache__` folder from my stub test run is still in `.github/integration-tests/`. Do you want to delete it yourself, or should I add `__pycache__/` to `.gitignore`? Then I'll finish the branch: the integration Compose and CI wiring, the integration test, the migration command and the docs.

---

## Turn 4

### User Prompt

> I want you to create an extension method from the TryParseCurrencyCode.

### Assistant Thinking

The user had meanwhile generated the `AddExchangeRates` migration and staged part of the branch. Moved the method next to `GetIsoCode` in `ECurrencyCodeExtensions`, made it null-safe and reset the out value on every failure path.

### Assistant Response

I moved `TryParseCurrencyCode` into `ECurrencyCodeExtensions` as a public extension method on `string?`, next to `GetIsoCode`. I still can't build here, so please run the unit tests locally.

- **New method:** `bool TryParseCurrencyCode(this string? isoCode, out ECurrencyCode currencyCode)`. It works the same as before: case doesn't matter, and only three ASCII letters are accepted, so `Enum.TryParse` can't turn numbers like `"978"` or comma lists like `"HUF,EUR"` into currencies.
- **Changes now that it's public:**
  - A `null` input returns `false` instead of throwing.
  - On failure, `currencyCode` is always reset to `default`, even when `Enum.TryParse` matched a name that `Enum.IsDefined` then rejected.
- **`FrankfurterExchangeRateClient`:** I removed the private method and its region, and the parsing loop now calls `quote.Name.TryParseCurrencyCode(out ECurrencyCode target)`.
- **Tests in `ECurrencyCodeExtensionsTests`:**
  - Codes in upper, lower and mixed case are accepted.
  - Every `ECurrencyCode` value converts to its ISO code and back under the `tr-TR` culture. That's the same check for the Turkish "i" problem your `GetIsoCode` test does.
  - Bad or unsupported input is rejected and returns the default value: `null`, empty, two or four letters, digits, comma lists, a leading space, `XAU`, and a non-ASCII letter (`HÜF`).

I saw you've already generated the `AddExchangeRates` migration and staged part of the branch. What's left there is the integration Compose and CI wiring for the stub, the integration test, and the docs.

```csharp
public static bool TryParseCurrencyCode(this string? isoCode, out ECurrencyCode currencyCode)
{
    if (isoCode is null || isoCode.Length != 3 || !isoCode.All(char.IsAsciiLetter))
    {
        currencyCode = default;
        return false;
    }

    if (Enum.TryParse(isoCode, ignoreCase: true, out currencyCode) && Enum.IsDefined(currencyCode))
    {
        return true;
    }

    currencyCode = default;
    return false;
}
```

---

## Turn 5

### User Prompt

> I don't think the IExchangeRateService method should throw exceptions. No other service does so.

### Assistant Thinking

Other services return FluentResults `Result` / `Result<T>` and use `Result.Fail(ValidationMessages.X)` for general errors (e.g. `InvalidCredentials`). Changed the service to return `Result<int>`, catch only the expected external-source failures (with a filter that distinguishes the `HttpClient` timeout from caller cancellation), and adjusted the worker to log failed results while keeping a catch-all for unexpected exceptions. Passed `result.Errors` to the logger directly to avoid eager string building.

### Assistant Response

`UpdateExchangeRatesAsync` now returns `Task<Result<int>>`, like your other services. I couldn't build here, so please run the unit tests.

- **Service:**
  - The client call is wrapped in a `try`/`catch`. When the API can't be reached (`HttpRequestException`), times out, or sends an unexpected response (`InvalidDataException`), the service logs a warning and returns `Result.Fail<int>(ValidationMessages.ExchangeRatesUnavailable)`. That's a general error with no property name, the same pattern as `InvalidCredentials`.
  - On success it returns `Result.Ok(count)`.
  - `HttpClient` reports its own timeout as a `TaskCanceledException`. That only counts as an API failure when the caller didn't ask to cancel; if you cancel, the exception passes through.
  - Anything else, such as a database error, still propagates, the same as in your other services.
- **Interface:** the `<exception>` docs are replaced by a `<returns>` that describes the failed result.
- **Resources:** I added `ExchangeRatesUnavailable` ("The exchange rates could not be fetched from the external source") to `ValidationMessages.resx` and edited `ValidationMessages.Designer.cs` by hand. Re-saving the resx in your IDE will regenerate it properly if needed.
- **Worker:**
  - A failed result is logged as a warning with its errors.
  - The catch-all is still there, but only for unexpected exceptions, which are logged as errors. Without it, a database error in the worker would stop the whole API.
- **Tests:**
  - The existing service tests now check `ResultAssert.IsSuccess` and read `result.Value`.
  - New: the three API failures (unreachable, invalid response, timeout) each return the general error and write nothing to the database.
  - New: when you cancel, the exception passes through.
  - New: an unexpected client exception isn't hidden.
  - The fake client got an `Exception` property for these tests.

The client still throws on purpose, the same as `ResendEmailClient`. Its interface documents those exceptions, and the service turns them into a failed result.

```csharp
private static bool IsExternalSourceFailure(Exception exception, CancellationToken cancellationToken)
{
    return exception switch
    {
        HttpRequestException or InvalidDataException => true,

        // The HTTP client reports its own timeout as a cancellation, which must not be
        // confused with the cancellation requested by the caller.
        TaskCanceledException => !cancellationToken.IsCancellationRequested,

        _ => false
    };
}
```

---

## Turn 6

### User Prompt

> Does the new exchange rate stub need an update in the integration test compose to be used?

### Assistant Thinking

Checked `.github/integration-tests/compose.yml` and the integration job of `ci.yml`: nothing points the API at the stub, and the job pulls `db resend-stub` before `up --pull never`.

### Assistant Response

Yes. Right now nothing points the API at the stub during integration tests, so the API container calls the real Frankfurter API.

That doesn't fail outright: the worker turns errors into a logged failed result, and GitHub's runners have internet access. But the test runs would depend on the network and on whatever rates the ECB published that day. The cross-currency balance tests on the next branch need fixed rates (1 EUR = 400 HUF and so on), so they would break.

**`.github/integration-tests/compose.yml` needs three changes:**
- On the `api` service, set `ExchangeRates__ApiUrl: http://exchange-rate-stub:8026/v1/`. Keep the `/v1/`, because the client builds its request paths from that base address.
- Also on `api`, add an `exchange-rate-stub` entry with `condition: service_healthy` under `depends_on`. Then `--wait` and the first worker run only start once the stub is answering.
- Add an `exchange-rate-stub` service set up like `resend-stub`: the same `python:3.12-alpine` image, user `65534:65534`, `read_only: true`, the script mounted read-only, and a health check against `/health` on port 8026. It doesn't need a published host port, because the tests read the stored rates from the database, not from the stub.

**`ci.yml` barely needs to change.** The step runs `docker compose pull db resend-stub` and then `up --pull never`. The new stub uses the same image as the Resend stub, so it's already pulled and nothing would fail. I'd still add `exchange-rate-stub` to the pull line and update the step name and comment, so the workflow says what it starts. No new environment variables are needed, and nothing changes in the README's local test steps either, since there's no new port.

**The test side is a separate gap.** Right now nothing checks that the worker actually stored the stub's rates. The plan is one `ApplicationTests` case that polls the `ExchangeRates` table until the EUR→HUF rate of 400 shows up, with an overall deadline.

Should I make these changes, together with that integration test?

---

## Turn 7

### User Prompt

> Yes, please do.

### Assistant Thinking

The user had committed the branch so far. Applied the Compose and CI changes (both YAML files parse), added a polling helper with a monotonic deadline and an `ApplicationTests` case, and updated the integration test sections of the README and `DOCUMENTATION.md`.

### Assistant Response

The stub is now part of the integration test stack, and there's a test that checks the worker stores its rates. I couldn't run any of it here (no .NET or Docker), so the next CI run, or the local commands in README section 2.8, will be the first real check. Both YAML files do parse.

**Compose override (`.github/integration-tests/compose.yml`):**
- The API gets `ExchangeRates__ApiUrl: http://exchange-rate-stub:8026/v1/` and waits on `exchange-rate-stub` being healthy before it starts.
- The new `exchange-rate-stub` service matches the Resend stub: `python:3.12-alpine`, user `65534:65534`, read-only, the script mounted read-only, and a health check on `/health`. It publishes no host port.
- I added a line about it to the header comment.

**CI (`ci.yml`):** the step now pulls `db resend-stub exchange-rate-stub` and is renamed "Start the database, the stubs and the API". No new environment variables were needed. The local commands in the README don't change either, because `up --wait api` starts the stub through `depends_on`.

**Integration test:**
- New `Infrastructure/TestExchangeRates.cs` holds the stub's rates as constants (400 HUF, 1.25 USD, 0.8 GBP per euro). Its `WaitUntilStoredAsync()` checks the database every 500 ms until the worker has stored a recent EUR→HUF rate, and fails after 60 seconds, timed with a `Stopwatch` so a clock change can't affect it. The wait is needed because the worker runs separately from the readiness check, so the rates can still be missing when the first test starts.
- New `ApplicationTests.TheWorkerStoresTheExchangeRatesOfTheExternalSource` checks three things:
  - the newest stored day is a weekday;
  - it has exactly the three currencies;
  - each rate equals the stub's value.
- The cross-currency fix branch can reuse the same helper and constants for its balance tests.

**Docs:** I updated the integration test parts of the README (the override bullets, the `ApplicationTests` and `Infrastructure` rows, the CI job description and the "what a green run means" sentence) and the integration testing row in `DOCUMENTATION.md`.

The worker itself still isn't described in `DOCUMENTATION.md`: there's no tech stack row or architecture section for it yet. Should I write that next, so this branch is complete before you merge it?

```yaml
  exchange-rate-stub:
    image: python:3.12-alpine
    user: "65534:65534"
    read_only: true
    command: ["python", "/stub/exchange_rate_stub.py", "8026"]
    volumes:
      - ./.github/integration-tests/exchange_rate_stub.py:/stub/exchange_rate_stub.py:ro
    healthcheck:
      test: ["CMD", "python", "-c", "import urllib.request; urllib.request.urlopen('http://127.0.0.1:8026/health')"]
      interval: 5s
      timeout: 5s
      retries: 5
```

---

## Turn 8

### User Prompt

> Yes, please do.

### Assistant Thinking

Read the structure of `DOCUMENTATION.md` (technology stack, backend architecture key decisions, data model, non-functional requirements) and the README backend sections, then added the worker documentation in matching style.

### Assistant Response

I've written up the worker in `DOCUMENTATION.md` and added a short note to the README. Both are docs-only changes and ready for you to review and commit.

**`DOCUMENTATION.md`:**
- **2.1 Technology Stack:** a new "Exchange rates" row explains the two choices:
  - **Frankfurter:** it's free, needs no API key (so no new secret), and uses one official ECB source, so derived cross rates stay consistent.
  - **v1:** it serves ECB data only. It's deprecated but still available, and the URL is configurable.
  - **In-process `BackgroundService` instead of a separate container:** it needs no extra image, build, scan or deployment, which suits a single-user system.
- **3.1 Backend Architecture:** a new "Background worker for the exchange rates" design note covers:
  - when the worker starts and how often it runs;
  - the scope created for each run;
  - the 30-day backfill, and why re-running is safe;
  - how failures are handled: the service returns a failed `Result`, and the worker's catch-all keeps the app running if something unexpected goes wrong;
  - that the health check doesn't depend on Frankfurter.

  I also added "exchange rates" to the list in the strongly-typed configuration note.
- **4. Data Model:** a new `ExchangeRate` block (key, columns, precision) and a paragraph saying the rates are written only by the worker, aren't exposed through the API, and are stored against the euro only, with cross rates derived from those. Currencies the ECB doesn't publish have no rows.
- **8. Observability:** a note that each run logs how many rates it stored and the newest date, with a warning when the newest rate is older than `MaxRateAgeDays`.
- **8. Scalability:** a note that with several replicas, every instance fetches the same rates. That's harmless (only missing rows are inserted, and a duplicate fails on the primary key and is retried next time), but a dedicated worker would avoid the extra requests.

**README, section 2.4:** after the startup paragraph, a few sentences say that the API fetches rates from Frankfurter at startup and every 6 hours, so it needs outbound HTTPS. Without it, the API still starts and stays healthy, and the failures are logged. The `ExchangeRates` settings are in `appsettings.json`.

That's everything planned for `feature/exchange-rate-worker`. Once you've built it, the unit and integration tests pass, and it's merged into `dev`, I can start `fix/cross-currency-transfers` from there.

---

## Turn 9

### User Prompt

> Export

### Assistant Response

Exported to `Prompts/exchange-rate-worker.md`.
