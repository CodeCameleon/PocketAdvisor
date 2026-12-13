using Microsoft.Extensions.Configuration;
using NUnit.Framework;
using PocketAdvisor.WebApplication.Extensions;

namespace PocketAdvisor.UnitTests.Web;

[TestFixture]
public sealed class ConfigurationExtensionsTests
{
    /// <summary>
    /// Creates a configuration with the given value for the base URL of the Resend API.
    /// </summary>
    /// <param name="apiUrl">
    /// The value of <c>Resend:ApiUrl</c>, or <see langword="null" /> to leave it out.
    /// </param>
    /// <returns>The configuration.</returns>
    private static IConfiguration CreateConfiguration(string? apiUrl)
    {
        Dictionary<string, string?> values = [];

        if (apiUrl is not null)
        {
            values["Resend:ApiUrl"] = apiUrl;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void AMissingResendApiUrlMeansTheRealResendApi(string? apiUrl)
    {
        Assert.That(CreateConfiguration(apiUrl).GetResendApiUrl(), Is.Null);
    }

    [TestCase("http://resend-stub:8025")]
    [TestCase("https://api.example.test/resend/")]
    public void AnAbsoluteHttpResendApiUrlIsReturned(string apiUrl)
    {
        Assert.That(
            CreateConfiguration(apiUrl).GetResendApiUrl(),
            Is.EqualTo(new Uri(apiUrl))
        );
    }

    [TestCase("resend-stub:8025/emails")]
    [TestCase("/emails")]
    [TestCase("ftp://resend-stub")]
    public void AResendApiUrlThatIsNotAnAbsoluteHttpUrlIsRejected(string apiUrl)
    {
        IConfiguration configuration = CreateConfiguration(apiUrl);

        Assert.That(
            configuration.GetResendApiUrl,
            Throws.InvalidOperationException.With.Message.Contains("Resend:ApiUrl")
        );
    }

    [Test]
    public void TheMetricsPortIsReadFromTheTelemetrySection()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Telemetry:MetricsPort"] = "9464" })
            .Build();

        Assert.That(configuration.GetTelemetryMetricsPort(), Is.EqualTo(9464));
    }

    [TestCase(null)]
    [TestCase("0")]
    [TestCase("-1")]
    public void AMissingOrInvalidMetricsPortIsRejected(string? metricsPort)
    {
        Dictionary<string, string?> values = [];

        if (metricsPort is not null)
        {
            values["Telemetry:MetricsPort"] = metricsPort;
        }

        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();

        Assert.That(
            configuration.GetTelemetryMetricsPort,
            Throws.InvalidOperationException.With.Message.Contains("Telemetry:MetricsPort")
        );
    }
}
