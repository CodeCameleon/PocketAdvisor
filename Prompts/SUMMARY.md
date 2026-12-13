# AI Assistance Summary — PocketAdvisor

This document summarizes which parts of the PocketAdvisor project were built with AI assistance, highlighting examples of where the AI performed well and where it fell short, and how the AI-supported work was checked. The application features were built first (until May 2026); the delivery and operations work (containers, CI, security, Kubernetes, GitOps, observability, infrastructure as code and reliability) followed from September 2026 and is covered in its own sections. The exported conversations are the other files of this folder.

---

## Areas of AI Assistance

### Backend

| Area | Files / Features |
|---|---|
| Base infrastructure | `BaseController` validation helper, `BaseService`, `BaseRepository` generics |
| Auth | JWT configuration, Swagger JWT security definition, token claim extraction, refresh endpoint |
| Account endpoints | `POST /api/accounts`, `DELETE /api/accounts/{id}`, `PATCH /api/accounts/{id}/name`, `GET /api/accounts` |
| Category endpoints | `POST /api/categories/personal`, `POST /api/categories/global`, `PATCH` name routes, `DELETE` routes with restrict-constraint handling |
| Transaction endpoints | Create, delete, get (with `TransactionItem` includes), transfer logic |
| Item endpoints | Create, delete, update name |
| Data seeder | 2 users, 8 global categories, 25 transactions |
| Secret management | `SecretManager` using `NeoSmart.SecureStore` |
| Exception middleware | Global error handling pipeline |
| Email verification & password reset | Full endpoint + token flow |

### Frontend

| Area | Files / Features |
|---|---|
| Services & models | All TypeScript enums, 10+ interfaces, 6 focused services (`AccountService`, `CategoryService`, `ItemService`, `TransactionService`, `SessionService`, `UserService`), `SessionInterceptor` |
| Route guards | `authGuard`, `noAuthGuard`, `adminGuard` (JWT role decode) |
| Angular Material theme | Full M3 `material-theme.scss` with 6 custom palettes and all tonal stops |
| Auth module | Login, Register, ForgotPassword pages, `AuthCardComponent`, `ApiErrorService` |
| Accounts module | Account list, create dialog, delete dialog, rename dialog, account transactions page, create transaction dialog (FormArray, transfer support, nested `ApiErrorService` path parsing) |
| Categories module | Personal + global category list with create/rename/delete dialogs |
| Admin module | `adminGuard`, global category management page |
| Navbar | Routing integration, `isLoggedIn` signal fix |

### Delivery and operations

| Area | Files / Features | Transcript |
|---|---|---|
| Containers | Multi-stage Dockerfiles of the API and the web image, Compose with health checks, hadolint | `backend-dockerization.md`, `frontend-dockerization.md`, `dockerfile-linting.md` |
| Static checks | `global.json`, analyzers in `Directory.Build.props`, NuGet lock files, `.editorconfig`, ESLint and Prettier | `backend-static-checks.md`, `frontend-static-checks.md` |
| Tests | Backend unit tests with fakes, frontend unit tests, integration tests against the built image with stubs for Resend and the exchange rates | `backend-unit-tests.md`, `frontend-unit-tests.md`, `backend-integration-tests.md` |
| CI | The `ci.yml` pipeline, job dependencies, build once and scan the same artifact, status badges | `ci-workflow.md`, `ci-status-badges.md` |
| Supply chain and secrets | Trivy scan and security gate, SBOM, provenance and SBOM attestations, GHCR publishing, base images pinned by digest, SecureStore rotation | `artifact-integrity-and-publishing.md`, `security-audit-and-hardening.md`, `Export-SecretManagement.md` |
| Background work | Exchange rate worker with an external API, cross-currency transfers | `exchange-rate-worker.md`, `cross-currency-transfers.md` |
| Kubernetes | Helm chart with a values schema, Kind cluster, deploy scripts, dev and staging, rollback, connection draining | `helm-kind-deployment.md`, `rollout-connection-draining.md` |
| GitOps | Argo CD Applications, release workflow with promotion pull requests | `argocd-gitops-delivery.md` |
| Observability | OpenTelemetry metrics, request logging, Prometheus, Loki, Alloy, Grafana dashboards, SLOs and burn-rate alerts | `observability-and-slos.md` |
| Reliability | k6 load tests with the SLOs as thresholds (baseline, release under load, database loss), backup and restore with a drill in CI, the rollback postmortem | this session (exported at the end) |

---

## Examples Where AI Did Well

### Full account endpoint stack — first attempt (`account-controller.md`)

The AI read the entire codebase before writing a single line, finding the existing empty `IAccountRepository`, the validator discovery pattern, `ValidationMessages.resx` + `Designer.cs`, and the `BaseController`/`BaseService`/`BaseRepository` generics. It then produced a complete, build-passing stack in one turn: `CreateAccountRequest`, `CreateAccountRequestValidator`, service interface and implementation, DI registration, and `AccountController`. All design choices were correct on first attempt — `[Authorize]` at controller level, `201 Created` response, service receiving `userId` as a parameter to keep HTTP concerns out of the service layer.

### Complete frontend service layer — single session (`angular-services.md`)

In one session the AI generated all TypeScript enums (correctly mirroring the C# enums), all request/response model interfaces, six focused services matching the controller split, `SessionService` with `localStorage` and `tap` side effects, and a working `HttpInterceptorFn` interceptor — all wired into `app.config.ts`. It proactively suggested splitting the service layer by controller (rather than a monolithic `ApiService`) without being asked.

### Pre-planned constraint discovery — category delete (`category-delete-endpoints.md`)

Before writing any code, the AI found the `DeleteBehavior.Restrict` constraint on the `Transaction → Category` foreign key in `PocketAdvisorDbContext`, correctly predicted that a raw delete would throw at the database level, and designed the 400 "category has transactions" business rule accordingly. Service and controller were correct on first submission.

### Full categories module — single turn (`categories-page-component.md`)

The AI mirrored the accounts page pattern exactly — same signal structure, same dialog open/close/refresh cycle — and built `CategoryList` plus all three dialogs (create, rename, delete) in one response. No functional issues were reported.

### Runtime error diagnosis

When given error messages, the AI diagnosed root causes accurately and quickly on several occasions: `JwtSecurityTokenHandler.DefaultInboundClaimTypeMap` remapping `sub` to a WS-Federation URI, `DeleteBehavior.Restrict` throwing on category deletion, and a `System.MissingMethodException` caused by a `Microsoft.OpenApi` version conflict with Swashbuckle.

### Delivery and operations

**Diagnosis from CI logs (`rollout-connection-draining.md`, `argocd-gitops-delivery.md`).** Given only a failed job log, the AI matched the 10.1 s gap before a silent failure to the `--max-time 10` of one `curl`, and the pod events to a request that reached a terminating pod. In the Argo CD job it noticed an `InvalidSpecError` that a retry had hidden in a *passing* run, traced it to the order in which the project and the Applications were applied, and fixed it with a sync wave.

**Reviewing its own earlier design (`artifact-integrity-and-publishing.md`).** Asked whether the artifact handling met the grading criterion, it found that the hash check it had built earlier was circular (the expected hashes travelled in the same artifact as the images) and replaced it with the outputs of the build job, then added provenance and SBOM attestations.

**Keeping the documentation true (`observability-and-slos.md`).** Asked to fix mistakes in the documentation, it checked each statement against its source (`global.json`, `Directory.Packages.props`, `package.json`) and listed nine outdated versions with the file each correction came from.

**Testing the restore before trusting it (reliability session).** The restore script was run against a real PostgreSQL with a stand-in for `kubectl`: a normal restore with an open session, a database that no longer existed, a dump with a wrong checksum, and a truncated dump with a matching checksum. Each case was checked to leave the data as intended before the script went into CI.

---

## Examples Where AI Struggled

### Angular Material M3 palette nesting — 5+ turns (`auth-module.md`, `angular-material-custom-theme.md`)

The AI did not know that Angular Material M3's `mat.theme()` requires sub-palettes (`error`, `neutral`, `neutral-variant`) to be nested inside the primary palette map rather than passed as separate top-level keys. This caused all tonal stop CSS variables to render as blank `light-dark(,)` values. Diagnosing the issue required the user to copy the computed DOM variables across multiple turns. It took five or more turns to fully resolve all missing stops — the longest single debugging sequence in the project.

### Frontend `Validators` added despite project convention — multiple files

The project convention is backend-only validation: no `Validators` on reactive form controls, errors mapped exclusively via `ApiErrorService`. Despite this, the AI added `Validators.required` and `Validators.maxLength` in both `CreateAccountDialog` (Turn 2) and `CreateTransactionDialog` (Turn 4) and had to be told to remove them each time. This happened often enough that it was saved as a persistent memory rule, yet the AI still repeated the mistake on a new component.

### Category creation business logic — two bugs on first attempt (`category-creation-endpoints.md`)

Two logic errors in a single turn:
1. `CreatePersonalCategoryAsync` only checked for duplicate personal category names for that user — it missed the case where a global category with the same name already existed.
2. `CreateGlobalCategoryAsync` did not implement the absorption/promotion logic (re-pointing existing personal category transactions to the new global category, then deleting the personal categories). The user had to point both out explicitly before a corrected version was produced.

### Category name update — two separate omissions (`category-name-update-endpoints.md`)

Two separate turns, two separate oversights:
1. The personal update route was `PATCH /api/categories/{id}/name` — missing the `/personal` prefix, inconsistent with all other personal category routes.
2. `UpdateGlobalCategoryNameAsync` was missing the personal-category consolidation block that `CreateGlobalCategoryAsync` already had. The absorption logic was not carried over when renaming a global category to a name held by personal categories.

### Transaction dialog item row layout — 7 turns (`account-transactions-create-dialog.md`)

The CSS grid layout for the item rows inside the create transaction dialog required seven consecutive correction turns: overflow clipping, 2-row vs. 1-row grid, column ratio attempts (3fr/2fr, 2fr/3fr, 1fr/2fr), gap sizing, and column order. The AI never converged on the right layout from a description alone and required repeated manual correction to reach the final result.

### Missing `formArrayName` attribute (`account-transactions-create-dialog.md`)

The items `FormArray` template was missing `formArrayName="items"` on the container element. Angular threw `Cannot find control with name: '0'` at runtime. A basic reactive forms requirement that was overlooked.

### `auth.css` not persisted to disk (`auth-module.md`)

The AI created `auth.css` in Turn 3 and added an `@import` in `styles.css`. By Turn 6 it turned out the file was never actually saved to disk during the session. All styles had ended up inside `auth-card.css` instead, and Angular's `ViewEncapsulation.Emulated` meant projected form content could not see those styles. The approach had to be redesigned.

### Amount display spacing (`account-transactions-page.md`)

The amount sign and value were rendered as two separate interpolation expressions — `{{sign}}{{amount | currency}}` — causing Angular to insert a space between them, producing `+ $50.00` instead of `+$50.00`. Required merging into a single string expression.

### Delivery and operations

**Tests in the wrong place (`backend-integration-tests.md`).** The first version ran the integration suite in-process, built from source, split into two categories, with the smoke test last. The user pointed out that it then said nothing about the image that ships and that a smoke test exists to fail fast. The suite was moved after the image build, against the built image, smoke test first.

**A guard that could never fire (`rollout-connection-draining.md`).** The AI protected a pair of chart values with a template `fail`. In `helm lint` a `fail` only logs, so the guard accepted the invalid value. The negative control of CI caught it; the chart now computes the grace period from two values so an invalid pair cannot be set.

**Analyzer warnings left in generated code (`backend-unit-tests.md`, `observability-and-slos.md`).** Generated tests and middleware compiled but carried warnings the IDE showed: nullable references, an uncached `JsonSerializerOptions`, constant arrays as arguments, `GC.SuppressFinalize` without a finalizer, and expensive arguments to a log call (which took a second attempt). The user reported each one from Rider.

**Breaking the project's conventions.** The exchange rate service first threw exceptions, while every other service returns a `Result`; the user had to point it out (`exchange-rate-worker.md`). In `observability-and-slos.md` the work started without a new branch, against the branch model.

**Missing knowledge without tools.** Helm, Kind and Docker were not available in the AI's sandbox, so chart changes were checked only by parsing and by reading the template; the first real check was always CI. In the reliability session the download of k6 was blocked, so the SHA-256 of the pinned k6 release had to be recorded by the user.

---

## How the AI-Supported Work Was Overseen

- **The AI never committed.** Every change was left uncommitted on a feature branch, reviewed and committed by the user, and merged into `dev` through a pull request with the required CI checks. The commit messages were written or approved by the user.
- **CI as the independent check.** Claims of the AI ("this should work") were not accepted until the pipeline showed them, and the failures in CI (the rollback race, the lint-mode guard, the Argo CD ordering) were fed back as logs, not as summaries.
- **Negative controls.** Checks that must fail are part of the pipeline (invalid chart values, a deleted secret in the history scan, untranslated OpenTofu input, a stale exchange rate in the rule tests), so a check that can never fire is found, as it was in the rollout fix.
- **Review questions before merging.** Most branches ended with "is this ready to merge?" or a request to check the work against the course notes and the grading criteria, and the AI was asked for rundowns before implementation where the scope was unclear.
- **Exported conversations.** Each session is exported to this folder with the reasoning, so a decision can be traced back to its context. Two branches have no transcript: the DevSecOps hardening (history secret scan, daily rescan, rotation drill) and the OpenTofu stacks.

---

## Patterns & Observations

**Backend was more reliable than frontend.** The AI consistently followed the layered architecture, matched existing naming conventions, and produced build-passing code. When backend mistakes occurred they were logical or business-rule oversights — not structural problems. The frontend had more iteration, particularly around Angular Material internals, CSS layout, and reactive forms conventions.

**REST endpoints were cleaner than UI components.** The AI read all relevant files, planned the full stack (request → validator → service → controller), and the code was immediately functional in most cases. UI components required more back-and-forth, especially around Angular Material-specific behavior that the AI either misunderstood or was simply not aware of.

**Operations work was checked by evidence, not by reading.** For the delivery and operations work the AI was most useful when it had a log, a failing check or a source to compare against, and least reliable where it had to remember tool behaviour (Helm lint mode, k6 and OpenTofu versions) without being able to run the tool.

**Recurring mistakes:**
- Adding frontend `Validators` despite the established convention (happened at least twice).
- Leaving analyzer warnings in generated C# code, found by the IDE rather than by the AI.
- Designing a check before asking what would make it fail (the in-process integration tests, the lint-mode guard, the circular hash check).
- Misunderstanding Angular Material M3 internals (palette nesting, `ViewEncapsulation`, CSS token names).
- Incomplete business logic for category operations on first attempt — the global/personal symmetry and absorption rules were complex enough to trip the AI up in both the Create and Update paths.

**Where the AI added the most value:**
- Large-scale scaffolding: generating entire module stacks (request, validator, service, controller, resource file entries) in one turn while correctly following established patterns.
- Proactive codebase reading before writing — the AI almost always read all relevant existing files first, which meant conventions were matched and existing patterns were reused.
- Debugging runtime errors given an error message — JWT claim remapping, version conflicts, EF Core constraint exceptions were all diagnosed accurately.
- Design rationale — the exported conversation files contain well-reasoned explanations for structural decisions that would otherwise not be documented.
