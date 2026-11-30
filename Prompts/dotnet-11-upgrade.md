# .NET 11 SDK and Target Framework Upgrade

**Date:** 2026-11-30

---

## Turn 1

### User Prompt

> I want you to bump the dotnet SDK to 11 on a new feature branch

### Assistant Thinking

Explored the repository on the `dev` branch. Places that pin the .NET version: `Backend/global.json` (SDK `10.0.100`, `rollForward: latestFeature`), `Backend/Dockerfile` (build stage `dotnet/sdk:10.0`), `Backend/Directory.Build.props` (`net10.0`), `Backend/Directory.Packages.props` (Microsoft packages on 10.0.x) and `README.md` (".NET 10 SDK" prerequisite). CI (`.github/workflows/ci.yml`) installs the SDK through `actions/setup-dotnet` with `global-json-file: Backend/global.json`, so it follows `global.json` automatically.

Found that Dependabot PR #21 had already moved the Dockerfile runtime stage to `aspnet:11.0`, while the projects still target `net10.0`, so the container most likely cannot start. A separate Dependabot branch (`dependabot/docker/Backend/dev/dotnet/sdk-11.0`) makes the same SDK image change.

Confirmed on the .NET download pages that the .NET 11 SDK 11.0.100 is GA. Git needed delete permission in the connected folder (for its own `.lock` files); requested it once, then pulled `dev` and created `feature/dotnet-11-sdk`. A local build could not be run: neither the device sandbox nor the cloud workspace could download the .NET SDK (proxy 403).

### Assistant Response

I've created the `feature/dotnet-11-sdk` branch from an up-to-date `dev` and moved the SDK to 11. Nothing is committed (project rules), so the changes are waiting in your working tree:

- **`Backend/global.json`**: SDK `10.0.100` → `11.0.100`. CI reads this through `setup-dotnet`'s `global-json-file`, so the pipeline picks up the change automatically.
- **`Backend/Dockerfile`**: the build stage now uses `dotnet/sdk:11.0` instead of `10.0`.
- **`README.md`**: the prerequisites now say ".NET 11 SDK".

I couldn't build it. The sandbox has no .NET and can't download it. Before you commit, run `dotnet restore --locked-mode && dotnet format --verify-no-changes && dotnet build -c Release` in `Backend`. Your build turns every warning into an error and uses the latest analyzer rules (`TreatWarningsAsErrors` with `AnalysisLevel=latest`), so any new SDK 11 analyzer warnings will fail the build.

**A problem that's already on `dev`:** PR #21 (Dependabot) changed the runtime image to `aspnet:11.0`, but the projects still target `net10.0`. A .NET 10 app won't run on a runtime that only has 11 unless roll-forward is configured, so the backend container probably fails at startup right now. The SDK bump alone doesn't fix this. There are two clean fixes:

1. **Go fully to .NET 11:** change `TargetFramework` to `net11.0`, move the `Microsoft.*`/`System.*` 10.0.x packages to 11.0.x, and regenerate the `packages.lock.json` files. CI's locked restore fails if the lock files don't match. `Documentation/DOCUMENTATION.md` would also need its ".NET 10" line updated.
2. **Stay on .NET 10 for now:** set the runtime image back to `aspnet:10.0`.

Option 1 fits a branch named "dotnet-11" better. I can make those edits, but you'd need to regenerate the lock files on your machine. Once this branch is merged, you can close Dependabot's `sdk-11.0` PR, because this branch makes the same change.

---

## Turn 2

### User Prompt

> Go with option 1

### Assistant Thinking

NuGet's API was blocked from both sandboxes, so package versions were checked through web search and the nuget.org pages: the Microsoft EF Core / ASP.NET Core / Extensions 11.0.0 packages are stable (released 2026-11-10), and `Npgsql.EntityFrameworkCore.PostgreSQL` 11.0.0 is stable (2026-11-20). The Npgsql provider must match the EF Core major version, so it was moved too. Packages with their own versioning (`Microsoft.AspNetCore.Identity` 2.3.13, `Microsoft.OpenApi`, `Swashbuckle.AspNetCore`, `System.IdentityModel.Tokens.Jwt`) were left alone. The only remaining `net10.0` references are in the eight `packages.lock.json` files, which have to be regenerated with the SDK.

### Assistant Response

The backend on `feature/dotnet-11-sdk` now targets .NET 11. I haven't run a build or restore, and the lock files still need regenerating before CI will pass. Nothing is committed.

**What changed on top of the SDK bump:**
- **`Backend/Directory.Build.props`**: `net10.0` → `net11.0`. This matches the `aspnet:11.0` runtime image, so the container should be able to start again.
- **`Backend/Directory.Packages.props`**: the nine Microsoft/System packages that were on 10.0.x are now on 11.0.0. EF Core 11.0.0 shipped on 11/10/2026. I also moved `Npgsql.EntityFrameworkCore.PostgreSQL` from 10.0.3 to 11.0.0, which has been stable since 11/20/2026. It has to match the EF Core major version.
- **Not changed:** `Microsoft.AspNetCore.Identity` 2.3.13, `Microsoft.OpenApi`, `Swashbuckle` and the JWT token package. These have their own version numbers, separate from .NET's.
- **`Documentation/DOCUMENTATION.md`**: the runtime and ORM rows now say .NET 11 and EF Core 11.

**What you need to do:** run these in `Backend` on your machine:

```
dotnet restore --force-evaluate
dotnet format --verify-no-changes
dotnet build -c Release
```

The first command regenerates the eight `packages.lock.json` files, which still have `net10.0` sections. CI restores in locked mode, so it fails until they're updated. If a migration is pending, `dotnet ef migrations add` will update the model snapshot to EF 11.

**Things to be aware of for the course:**
- **Support length:** .NET 10 is an LTS release and .NET 11 is STS, so 11 has a shorter support window. I worded the documentation as "the latest release" so it doesn't claim LTS. If your reviewers prefer LTS, option 2 is the safer choice.
- **Wrong C# version in the docs:** the documentation already listed **C# 13** before this change, which was wrong for .NET 10 too. The project uses `LangVersion=latest`, so I'd change that row to say the project uses the newest C# version.
- **Leftover Dependabot PR:** you can close Dependabot's `sdk-11.0` PR once this branch is merged.

---

## Turn 3

### User Prompt

> Export

### Assistant Response

Exported to `Prompts/dotnet-11-upgrade.md`.
