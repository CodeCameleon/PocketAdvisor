using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PocketAdvisor.IntegrationTests.Infrastructure;

namespace PocketAdvisor.IntegrationTests.Api;

/// <summary>
/// The metrics as Prometheus scrapes them: the measurement contract of Documentation/OBSERVABILITY.md
/// checked on the running image.
/// </summary>
[TestFixture]
public sealed partial class MetricsTests
{
    private const string RequestCount = "http_server_request_duration_seconds_count";

    private const string ExchangeRateUpdates = "pocketadvisor_exchange_rate_updates_total";

    private const string ExchangeRateLastSuccess = "pocketadvisor_exchange_rate_last_success_timestamp_seconds";

    /// <summary>
    /// The exporter caches its response for a moment, so a new value may take a few scrapes to appear.
    /// </summary>
    private static readonly TimeSpan ScrapeTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The pause between two scrapes while waiting for a value.
    /// </summary>
    private static readonly TimeSpan ScrapeInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// One sample of the scrape: a metric name, its labels and its value.
    /// </summary>
    /// <param name="Name">The name of the metric.</param>
    /// <param name="Labels">The labels of the sample.</param>
    /// <param name="Value">The value of the sample.</param>
    private sealed record Sample(string Name, IReadOnlyDictionary<string, string> Labels, double Value)
    {
        /// <summary>
        /// Gets the value of a label, or <see langword="null" /> if the sample does not have it.
        /// </summary>
        /// <param name="name">The name of the label.</param>
        /// <returns>The value of the label.</returns>
        public string? Label(string name)
        {
            return Labels.GetValueOrDefault(name);
        }
    }

    [GeneratedRegex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")]
    private static partial Regex GuidPattern();

    [Test]
    public async Task TheRequestsAreCountedByRouteTemplateAndStatusCode()
    {
        using (HttpClient client = TestApi.CreateClient())
        {
            using HttpResponseMessage accounts = await client.GetAsync(Routes.Accounts);
            using HttpResponseMessage account = await client.DeleteAsync(Routes.Account(Guid.NewGuid()));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(accounts.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
                Assert.That(account.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            }
        }

        List<Sample> samples = await WaitForSampleAsync(s =>
            s.Name == RequestCount &&
            s.Label("http_route") == "api/accounts/{id:guid}" &&
            s.Label("http_request_method") == "DELETE" &&
            s.Label("http_response_status_code") == "401" &&
            s.Value >= 1
        );

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                samples,
                Has.Some.Matches<Sample>(s =>
                    s.Name == RequestCount &&
                    s.Label("http_route") == "api/accounts" &&
                    s.Label("http_request_method") == "GET" &&
                    s.Label("http_response_status_code") == "401"
                )
            );

            // The route template keeps the number of series bounded: no identifier may become a label value.
            Assert.That(
                samples.Where(s => s.Name == RequestCount)
                    .Select(s => s.Label("http_route") ?? string.Empty),
                Has.None.Matches<string>(route => GuidPattern().IsMatch(route))
            );
        }
    }

    [Test]
    public async Task TheExchangeRateWorkerReportsItsUpdatesAndItsLastSuccess()
    {
        await TestExchangeRates.WaitUntilStoredAsync();

        List<Sample> samples = await WaitForSampleAsync(s =>
            s.Name == ExchangeRateUpdates && s.Label("outcome") == "success" && s.Value >= 1
        );

        double now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        using (Assert.EnterMultipleScope())
        {
            // The failure series exists from the start, so "no failure" is a 0 and not a missing series.
            Assert.That(
                samples,
                Has.Some.Matches<Sample>(s =>
                    s.Name == ExchangeRateUpdates && s.Label("outcome") == "failure"
                )
            );
            Assert.That(
                samples.Where(s => s.Name == ExchangeRateLastSuccess).Select(s => s.Value),
                Has.Some.InRange(now - 3600, now + 60)
            );
        }
    }

    [Test]
    public async Task TheMetricsAreServedInThePrometheusTextFormat()
    {
        using HttpClient client = TestApi.CreateMetricsClient();
        using HttpResponseMessage response = await client.GetAsync(Routes.Metrics);

        await HttpAssert.HasStatusAsync(response, HttpStatusCode.OK);
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/plain"));
    }

    [Test]
    public async Task TheMetricsAreNotServedOnTheApiPort()
    {
        using HttpClient client = TestApi.CreateClient();
        using HttpResponseMessage response = await client.GetAsync(Routes.Metrics);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task TheApiIsNotServedOnTheMetricsPort()
    {
        using HttpClient client = TestApi.CreateMetricsClient();
        using HttpResponseMessage health = await client.GetAsync(Routes.Health);
        using HttpResponseMessage accounts = await client.GetAsync(Routes.Accounts);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(health.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(accounts.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }
    }

    /// <summary>
    /// Scrapes the metrics port until a sample matches the condition, asynchronously.
    /// </summary>
    /// <param name="condition">The condition the expected sample meets.</param>
    /// <returns>
    /// A task that represents the asynchronous operation. The task result contains every sample
    /// of the scrape in which the expected sample was found.
    /// </returns>
    private static async Task<List<Sample>> WaitForSampleAsync(Func<Sample, bool> condition)
    {
        using HttpClient client = TestApi.CreateMetricsClient();
        Stopwatch stopwatch = Stopwatch.StartNew();

        while (true)
        {
            using HttpResponseMessage response = await client.GetAsync(Routes.Metrics);
            await HttpAssert.HasStatusAsync(response, HttpStatusCode.OK);

            List<Sample> samples = Parse(await response.Content.ReadAsStringAsync());

            if (samples.Any(condition))
            {
                return samples;
            }

            if (stopwatch.Elapsed > ScrapeTimeout)
            {
                Assert.Fail(
                    $"No scrape contained the expected sample " +
                    $"within {ScrapeTimeout.TotalSeconds} seconds."
                );
            }

            await Task.Delay(ScrapeInterval);
        }
    }

    /// <summary>
    /// Parses the samples of a scrape in the Prometheus text format. Comments are skipped,
    /// and a timestamp after the value is ignored.
    /// </summary>
    /// <param name="body">The body of the scrape.</param>
    /// <returns>The samples.</returns>
    private static List<Sample> Parse(string body)
    {
        List<Sample> samples = [];

        foreach (string line in body.Split('\n'))
        {
            string trimmed = line.Trim();

            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
            {
                continue;
            }

            int labelsStart = trimmed.IndexOf('{', StringComparison.Ordinal);
            int nameEnd = trimmed.IndexOf(' ', StringComparison.Ordinal);
            Dictionary<string, string> labels = [];
            string name;
            string rest;

            if (labelsStart >= 0 && (nameEnd < 0 || labelsStart < nameEnd))
            {
                name = trimmed[..labelsStart];
                int labelsEnd = ParseLabels(trimmed, labelsStart + 1, labels);
                rest = trimmed[(labelsEnd + 1)..];
            }
            else
            {
                name = trimmed[..nameEnd];
                rest = trimmed[nameEnd..];
            }

            string value = rest.Trim().Split(' ')[0];
            samples.Add(new(name, labels, double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture)));
        }

        return samples;
    }

    /// <summary>
    /// Parses the labels of a sample. The values are quoted and may contain braces,
    /// commas and escaped characters, as route templates do.
    /// </summary>
    /// <param name="line">The line of the sample.</param>
    /// <param name="position">The position right after the opening brace.</param>
    /// <param name="labels">The dictionary the labels are added to.</param>
    /// <returns>The position of the closing brace.</returns>
    private static int ParseLabels(string line, int position, Dictionary<string, string> labels)
    {
        while (line[position] != '}')
        {
            int equals = line.IndexOf('=', position);
            string labelName = line[position..equals].Trim().TrimStart(',').Trim();
            StringBuilder labelValue = new();

            position = equals + 2;

            while (line[position] != '"')
            {
                if (line[position] == '\\')
                {
                    position++;
                }

                labelValue.Append(line[position]);
                position++;
            }

            labels[labelName] = labelValue.ToString();
            position++;

            while (line[position] is ',' or ' ')
            {
                position++;
            }
        }

        return position;
    }
}
