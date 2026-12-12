# Global Category Name Uniqueness Fix

**Date:** 2026-12-10

---

## Turn 1

### User Prompt

> Fix the duplicate global category names audit finding on a new feature branch.

### Assistant Thinking

- Found the finding in `Documentation/AUDIT.md` (Medium): the unique index on `Categories (Name, UserId)` uses standard NULL semantics, so two global categories (`UserId IS NULL`) with the same name are allowed by the database.
- Repo was on `dev`, clean; branch naming in history follows `fix/...`, so created `fix/duplicate-global-category-names` from `dev`.
- Stack: EF Core 11 + Npgsql.EntityFrameworkCore.PostgreSQL 11, `net11.0`, `postgres:19-alpine` in Compose (NULLS NOT DISTINCT requires PostgreSQL 15+).
- `CategoryService.CreateGlobalCategoryAsync` already checks for an existing global category before inserting, but that check is racy; only the database index can guarantee uniqueness.
- No .NET SDK was available on the device or in the cloud workspace, and the SDK/NuGet hosts were blocked by the network allowlist, so `dotnet ef migrations add` could not be run. The migration, its Designer file and the snapshot change were written by hand, matching the existing migrations' format (UTF-8 BOM + CRLF). The Designer was generated from the updated snapshot body.
- Integration tests run against the built image over HTTP only, so the regression test uses concurrent HTTP requests instead of direct DbContext access.

### Assistant Response

I fixed the duplicate global category names finding on a new branch, `fix/duplicate-global-category-names`, created from `dev`. Nothing is committed, per the project rules. I couldn't build or run anything: there's no .NET SDK in this environment, and the download hosts for it are blocked.

**What changed**
- **`PocketAdvisorDbContext.cs`:** the `(Name, UserId)` unique index on `Categories` now treats NULLs as equal, via `.AreNullsDistinct(false)` (PostgreSQL's `NULLS NOT DISTINCT`). Global categories have `UserId = NULL`, so two of them with the same name now collide. A comment explains why.

```csharp
modelBuilder.Entity<Category>(entity =>
{
    // Global categories have a null UserId. With the default NULLS DISTINCT semantics
    // two global categories with the same name would not conflict, so NULLs are
    // treated as equal here (NULLS NOT DISTINCT, PostgreSQL 15+).
    entity.HasIndex(c => new { c.Name, c.UserId })
        .IsUnique()
        .AreNullsDistinct(false);
    ...
});
```

- **New migration `20261210115000_GlobalCategoryNamesUnique`:** drops `IX_Categories_Name_UserId` and recreates it with `NULLS NOT DISTINCT`. `Down` restores the old index. Because I couldn't run the migration tool, I wrote this migration, its Designer file and the model snapshot change by hand. They match the format and line endings of the existing migration files.

```csharp
protected override void Up(MigrationBuilder migrationBuilder)
{
    migrationBuilder.DropIndex(
        name: "IX_Categories_Name_UserId",
        table: "Categories"
    );

    migrationBuilder.CreateIndex(
        name: "IX_Categories_Name_UserId",
        table: "Categories",
        columns: ["Name", "UserId"],
        unique: true
    )
        .Annotation("Npgsql:NullsDistinct", false);
}
```

Snapshot addition:

```csharp
NpgsqlIndexBuilderExtensions.AreNullsDistinct(b.HasIndex("Name", "UserId"), false);
```

- **`CategoryTests.cs`:** a new integration test sends 5 parallel "create global category" requests with the same name. It checks that exactly one succeeds and exactly one category with that name exists. The service already checks for duplicates before inserting, but parallel requests can all pass that check, so only the database index catches this case.
- **`AUDIT.md`:** removed the finding, as with your earlier fixes.

**Before you commit, please run locally:**
- `dotnet build` (warnings count as errors in this repo)
- `dotnet ef migrations has-pending-model-changes`, which confirms the hand-written snapshot matches the model
- the integration tests

**Things to know**
- **Requests that lose the race now fail with an error.** In the new test, the parallel requests that lose fail on the database's unique-key error, which most likely comes back as a 500 rather than the usual "name already exists" error. No duplicate gets saved, but the response isn't clean. A small follow-up could catch the Postgres unique-violation error (code `23505`) in `CreateGlobalCategoryAsync` and return `CategoryNameAlreadyExists`. Personal categories have the same race.
- **The migration fails if duplicates already exist.** It stops on a database that already has duplicate global categories. PostgreSQL rolls the migration back, so nothing is left half-done. The seeded data has no duplicates.
- **PostgreSQL 15 or newer is needed.** Compose uses 19, so that's fine.

---

## Turn 2

### User Prompt

> Captured variable is disposed in the outer scope
> CategoryTests:132
> Can you fix this?

### Assistant Thinking

The warning (Rider/ReSharper "AccessToDisposedClosure") came from the `Enumerable.Range(...).Select(_ => administrator.Client.PostAsJsonAsync(...))` lambda capturing the `using` variable `administrator`. It was a false positive since `Task.WhenAll` completes before disposal, but removing the closure is cleaner. The user had meanwhile edited the test (removed the explanatory comment, reformatted the asserts); those edits were kept.

### Assistant Response

I fixed it in `CategoryTests.cs`. The warning came from the `.Select(_ => administrator.Client.PostAsJsonAsync(...))` lambda. It captures `administrator`, which is a `using` variable, and that pattern triggers the warning.

In this case it was a false alarm: `Task.WhenAll` finishes all the requests before `administrator` is disposed. Still, the code is cleaner without the warning, so I removed the lambda. The requests are now started in a plain `for` loop that fills a task array, and then awaited with `Task.WhenAll`. Nothing captures `administrator` any more, and the test works exactly as before.

```csharp
Task<HttpResponseMessage>[] requests = new Task<HttpResponseMessage>[RequestCount];
for (int i = 0; i < RequestCount; i++)
{
    requests[i] = administrator.Client.PostAsJsonAsync(Routes.GlobalCategories, request);
}

HttpResponseMessage[] responses = await Task.WhenAll(requests);
```

I left your own edits to the test as they were: the removed comment and the reformatted asserts. Building or running the test still has to happen on your side, since this environment has no .NET SDK.

---

## Turn 3

### User Prompt

> Export

### Assistant Response

Exported to `Prompts/global-category-name-uniqueness.md`.
