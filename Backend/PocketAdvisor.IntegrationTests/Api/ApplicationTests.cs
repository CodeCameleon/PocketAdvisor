using System.Net;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using PocketAdvisor.Entities;
using PocketAdvisor.Enums;
using PocketAdvisor.IntegrationTests.Infrastructure;

namespace PocketAdvisor.IntegrationTests.Api;

[TestFixture]
public sealed class ApplicationTests
{
    [Test]
    public async Task TheHealthEndpointReportsHealthyWhenTheDatabaseIsReachable()
    {
        using HttpClient client = TestApi.CreateClient();
        using HttpResponseMessage response = await client.GetAsync(Routes.Health);

        await HttpAssert.HasStatusAsync(response, HttpStatusCode.OK);
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("Healthy"));
    }

    [Test]
    public async Task TheLivenessEndpointReportsHealthy()
    {
        using HttpClient client = TestApi.CreateClient();
        using HttpResponseMessage response = await client.GetAsync(Routes.Liveness);

        await HttpAssert.HasStatusAsync(response, HttpStatusCode.OK);
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("Healthy"));
    }

    [Test]
    public async Task TheSwaggerDocumentIsNotServedOutsideDevelopment()
    {
        using HttpClient client = TestApi.CreateClient();
        using HttpResponseMessage response = await client.GetAsync(Routes.SwaggerDocument);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task EveryMigrationIsAppliedAtStartup()
    {
        List<string> defined = await TestDatabase.QueryAsync(context =>
            Task.FromResult(context.Database.GetMigrations().ToList())
        );
        List<string> applied = await TestDatabase.QueryAsync(async context =>
            (await context.Database.GetAppliedMigrationsAsync()).ToList()
        );

        using (Assert.EnterMultipleScope())
        {
            Assert.That(defined, Is.Not.Empty);
            Assert.That(applied, Is.EqualTo(defined));
        }
    }

    [Test]
    public async Task TheMigrationsMatchTheCurrentModel()
    {
        // Fails when the entities or the DbContext were changed without adding a migration,
        // which would leave the database schema behind the code.
        bool hasPendingChanges = await TestDatabase.QueryAsync(context =>
            Task.FromResult(context.Database.HasPendingModelChanges())
        );

        Assert.That(hasPendingChanges, Is.False, "The model has changes that no migration contains.");
    }

    [Test]
    public async Task TheProductionConfigurationDoesNotSeedDemoData()
    {
        bool hasSeedUser = await TestDatabase.QueryAsync(context =>
            context.Users.AnyAsync(u =>
                u.Email == "admin@pocketadvisor.dev" || u.Email == "user@pocketadvisor.dev"
            )
        );

        Assert.That(hasSeedUser, Is.False, "The demo data must only be seeded in Development.");
    }

    [Test]
    public async Task TheWorkerStoresTheExchangeRatesOfTheExternalSource()
    {
        IReadOnlyList<ExchangeRate> rates = await TestExchangeRates.WaitUntilStoredAsync();

        DateOnly newest = rates.Max(er => er.Date);
        Dictionary<ECurrencyCode, decimal> newestRates = rates
            .Where(er => er.Date == newest)
            .ToDictionary(er => er.Target, er => er.Rate);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                newest.DayOfWeek,
                Is.Not.EqualTo(DayOfWeek.Saturday).And.Not.EqualTo(DayOfWeek.Sunday)
            );
            Assert.That(newestRates, Has.Count.EqualTo(3));
            Assert.That(newestRates[ECurrencyCode.Huf], Is.EqualTo(TestExchangeRates.EuroToForint));
            Assert.That(newestRates[ECurrencyCode.Usd], Is.EqualTo(TestExchangeRates.EuroToDollar));
            Assert.That(newestRates[ECurrencyCode.Gbp], Is.EqualTo(TestExchangeRates.EuroToPound));
        }
    }
}
