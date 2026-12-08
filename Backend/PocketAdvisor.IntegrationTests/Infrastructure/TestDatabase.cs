using Microsoft.EntityFrameworkCore;
using PocketAdvisor.DbContexts;

namespace PocketAdvisor.IntegrationTests.Infrastructure;

/// <summary>
/// Direct access to the database of the API under test, through the published port of its container.<br />
/// The tests use it only where the API offers no way: to make a user an administrator, and to check
/// what was stored, such as the hash of a password or the rows a delete should have removed.
/// </summary>
internal static class TestDatabase
{
    #region QueryAsync

    /// <summary>
    /// Runs a query on a new database context, but on the
    /// same database instance as the API under test.
    /// </summary>
    /// <param name="query">The query to run.</param>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <returns>The result of the query.</returns>
    public static async Task<T> QueryAsync<T>(Func<PocketAdvisorDbContext, Task<T>> query)
    {
        DbContextOptions<PocketAdvisorDbContext> options = new DbContextOptionsBuilder<PocketAdvisorDbContext>()
            .UseNpgsql(TestSettings.DatabaseConnectionString)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .Options;

        await using PocketAdvisorDbContext context = new(options);

        return await query(context);
    }

    #endregion
}
