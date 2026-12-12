# Account Balance SQL Aggregation Fix

**Date:** 2026-12-10

---

## Turn 1

### User Prompt

> Fix the balances calculated in memory audit finding on a new branch.

### Assistant Thinking

- Found the finding in `Documentation/AUDIT.md` (Medium): "`GetAccountsAsync` loads all transactions into memory". The file path in the audit (`PocketAdvisor.Domain/Services/AccountService.cs`) was outdated; the real file is `Backend/PocketAdvisor.Services/Implementations/AccountService.cs`.
- The old implementation loaded every account with `Include(IncomingTransactions).ThenInclude(TransactionItems)` and `Include(OutgoingTransactions).ThenInclude(TransactionItems)` (split query), then summed `TotalPrice` in memory.
- The balance has no `type` column as the audit suggested: it is `Account.Balance + Σ incoming TransactionItem.TotalPrice − Σ outgoing TransactionItem.TotalPrice`, where direction comes from `ToAccountId` / `FromAccountId`.
- Design choice: add a generic projection overload `GetAllAsync<TResult>(predicate, selector)` to `IBaseRepository` / `BaseRepository`. The service passes a `Select` expression, EF Core translates the nested `SelectMany(...).Sum(...)` into correlated `SUM` subqueries (with `COALESCE` to 0 for empty sets), so the balance formula stays in the service and the repository does not depend on response types.
- The unit-test fake `InMemoryRepository` needs the same overload (LINQ to Objects). Because the expression cannot use `?? []`, the test helpers must mirror EF semantics: navigation collections are empty lists, never `null`.
- Overload resolution checked: existing calls use `asSplitQuery:` / `includes:` named args or a single predicate, so no ambiguity. No Moq mocks implement `IBaseRepository`.
- Branched `fix/account-balance-sql-aggregation` from `dev`. No commit (project rule).
- Could not build/test: no .NET SDK on the device VM or in the cloud container, and the dotnet/NuGet hosts are blocked by the network allowlist.

### Assistant Response

I fixed the "balances calculated in memory" finding on the new branch `fix/account-balance-sql-aggregation`, made from `dev`. Nothing is committed, per the project rules. I couldn't build or run the tests: the .NET SDK isn't installed here, and the network blocks the .NET and NuGet download sites. I checked the diff by hand instead.

**What changed**
- **`AccountService.GetAccountsAsync`**: the code no longer loads every transaction and its items just to add them up. The query now builds each account's response in one step, and PostgreSQL works out the incoming and outgoing totals itself. The balance formula is the same as before: opening balance plus incoming minus outgoing.
- **`IBaseRepository` / `BaseRepository`**: added a general-purpose `GetAllAsync` variant that returns only the fields you select. The balance logic stays in the service, and the repository doesn't need to know about the response types. Existing calls aren't affected.
- **`InMemoryRepository` (unit-test fake)**: has the same new method, run in memory.
- **`AccountServiceTests`**:
  - Test accounts and transactions now start with empty transaction lists instead of `null`, which is what the database actually returns.
  - Added a test that an account with no transactions keeps its opening balance.
- **`AUDIT.md`**: removed this finding, the same way earlier fixes were handled.

The new service code:

```csharp
// The balance is aggregated by the database (correlated SUM subqueries),
// so the transactions and their items are never loaded into memory.
IReadOnlyList<AccountResponse> response = await AccountRepository.GetAllAsync(
    a => a.UserId == userId,
    a => new AccountResponse
    {
        Id = a.Id,
        Name = a.Name,
        CalculatedBalance = a.Balance
            + a.IncomingTransactions!
                .SelectMany(t => t.TransactionItems!)
                .Sum(ti => ti.TotalPrice)
            - a.OutgoingTransactions!
                .SelectMany(t => t.TransactionItems!)
                .Sum(ti => ti.TotalPrice),
        CurrencyCode = a.CurrencyCode
    }
);
```

The new repository method:

```csharp
public async Task<IReadOnlyList<TResult>> GetAllAsync<TResult>(Expression<Func<TEntity, bool>> predicate,
    Expression<Func<TEntity, TResult>> selector, CancellationToken cancellationToken = default)
{
    ArgumentNullException.ThrowIfNull(predicate);
    ArgumentNullException.ThrowIfNull(selector);

    List<TResult> results = await Entities
        .Where(predicate)
        .Select(selector)
        .ToListAsync(cancellationToken);

    LogEntitiesRetrieved(Logger, results.Count, EntityName);

    return results.AsReadOnly();
}
```

**What existing tests cover**
- An account with no transactions should come back with its opening balance, not `null` or an error. The integration test `ACreatedAccountIsListedWithATrimmedNameAndItsOpeningBalance` checks this against real Postgres.
- `TheCalculatedBalanceAddsIncomingAndSubtractsOutgoingTransactions` checks the full calculation against the database.

To confirm it all compiles and passes, run `dotnet test` in `Backend`. If you want the prompt transcript for this fix saved like the earlier ones, send "Export".

---

## Turn 2

### User Prompt

> Export

### Assistant Response

Exported to `Prompts/account-balance-sql-aggregation.md`.
