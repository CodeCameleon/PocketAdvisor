using System.Globalization;
using Npgsql;

namespace PocketAdvisor.IntegrationTests.Infrastructure;

/// <summary>
/// The settings of the test run, read from environment variables (see section 2.8 of the README).<br />
/// The CI job sets the same variables for the containers and for the tests, so both sides always agree.
/// </summary>
internal static class TestSettings
{
    #region Constants

    /// <summary>
    /// The base URL of the API under test.
    /// </summary>
    private const string ApiUrlVariable = "POCKETADVISOR_TEST_API_URL";

    /// <summary>
    /// The base URL of the metrics port of the API under test.
    /// </summary>
    private const string MetricsUrlVariable = "POCKETADVISOR_TEST_METRICS_URL";

    /// <summary>
    /// The base URL of the Resend stub that records the emails of the API.
    /// </summary>
    private const string EmailStubUrlVariable = "POCKETADVISOR_TEST_EMAIL_STUB_URL";

    /// <summary>
    /// The host of the database of the API under test.
    /// </summary>
    private const string DatabaseHostVariable = "POCKETADVISOR_TEST_DB_HOST";

    /// <summary>
    /// The published port of the database of the API under test.
    /// </summary>
    private const string DatabasePortVariable = "POCKETADVISOR_TEST_DB_PORT";

    /// <summary>
    /// The name of the database of the API under test.
    /// </summary>
    private const string DatabaseNameVariable = "POCKETADVISOR_TEST_DB_NAME";

    /// <summary>
    /// The database user.
    /// </summary>
    private const string DatabaseUsernameVariable = "POCKETADVISOR_TEST_DB_USERNAME";

    /// <summary>
    /// The password of the database user.
    /// </summary>
    private const string DatabasePasswordVariable = "POCKETADVISOR_TEST_DB_PASSWORD";

    /// <summary>
    /// The number of requests per window that the API under test allows on the authentication endpoints.
    /// </summary>
    private const string AuthenticationPermitLimitVariable = "POCKETADVISOR_TEST_AUTH_PERMIT_LIMIT";

    /// <summary>
    /// The length of the rate limiting window of the API under test in seconds.
    /// </summary>
    private const string RateLimitWindowSecondsVariable = "POCKETADVISOR_TEST_RATE_LIMIT_WINDOW_SECONDS";

    #endregion

    #region Properties

    /// <summary>
    /// The base URL of the API under test.
    /// </summary>
    public static Uri ApiUrl => GetUrl(ApiUrlVariable, "http://127.0.0.1:5078/");

    /// <summary>
    /// The base URL of the metrics port of the API under test.
    /// </summary>
    public static Uri MetricsUrl => GetUrl(MetricsUrlVariable, "http://127.0.0.1:9464/");

    /// <summary>
    /// The base URL of the Resend stub.
    /// </summary>
    public static Uri EmailStubUrl => GetUrl(EmailStubUrlVariable, "http://127.0.0.1:8025/");

    /// <summary>
    /// The connection string of the database of the API under test.
    /// </summary>
    public static string DatabaseConnectionString => new NpgsqlConnectionStringBuilder
    {
        Host = GetOrDefault(DatabaseHostVariable, "127.0.0.1"),
        Port = GetPositiveInt32(DatabasePortVariable, "5432"),
        Database = GetOrDefault(DatabaseNameVariable, "PocketAdvisor"),
        Username = GetRequired(DatabaseUsernameVariable),
        Password = GetRequired(DatabasePasswordVariable)
    }.ConnectionString;

    /// <summary>
    /// The number of requests per window that the API under test allows on the authentication endpoints.
    /// </summary>
    public static int AuthenticationPermitLimit => GetPositiveInt32(AuthenticationPermitLimitVariable);

    /// <summary>
    /// The length of the rate limiting window of the API under test.
    /// </summary>
    public static TimeSpan RateLimitWindow => TimeSpan.FromSeconds(
        GetPositiveInt32(RateLimitWindowSecondsVariable)
    );

    #endregion

    #region GetOrDefault

    /// <summary>
    /// Gets the value of the given environment variable, or the default value if it is not set.
    /// </summary>
    /// <param name="name">The name of the environment variable.</param>
    /// <param name="defaultValue">The value to use if the variable is missing or empty.</param>
    /// <returns>The value of the environment variable or the default value.</returns>
    private static string GetOrDefault(string name, string defaultValue)
    {
        string? value = Environment.GetEnvironmentVariable(name);

        if (string.IsNullOrWhiteSpace(value))
        {
            return defaultValue;
        }

        return value;
    }

    #endregion

    #region GetPositiveInt32

    /// <summary>
    /// Gets the positive integer value of the given environment variable.
    /// </summary>
    /// <param name="name">The name of the environment variable.</param>
    /// <param name="defaultValue">
    /// The value to use if the variable is not set, or
    /// <see langword="null" /> if it is required.
    /// </param>
    /// <returns>The value of the environment variable.</returns>
    /// <exception cref="InvalidOperationException">
    /// If the value is missing or not a positive integer.
    /// </exception>
    private static int GetPositiveInt32(string name, string? defaultValue = null)
    {
        string value = defaultValue is null ? GetRequired(name) : GetOrDefault(name, defaultValue);

        if (!int.TryParse(value, NumberStyles.None,
                CultureInfo.InvariantCulture, out int number) || number <= 0)
        {
            throw new InvalidOperationException(
                $"The environment variable '{name}' must be a positive integer."
            );
        }

        return number;
    }

    #endregion

    #region GetRequired

    /// <summary>
    /// Gets the value of the given environment variable.
    /// </summary>
    /// <param name="name">The name of the environment variable.</param>
    /// <returns>The value of the environment variable.</returns>
    /// <exception cref="InvalidOperationException">
    /// If the variable is missing or empty. The test fails instead of being skipped,
    /// because a skipped test has not checked anything.
    /// </exception>
    private static string GetRequired(string name)
    {
        string? value = Environment.GetEnvironmentVariable(name);

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                $"The environment variable '{name}' is required by the " +
                $"integration tests (see section 2.8 of the README)."
            );
        }

        return value;
    }

    #endregion

    #region GetUrl

    /// <summary>
    /// Gets the absolute URL in the given environment variable,
    /// ending with a slash so relative routes resolve under it.
    /// </summary>
    /// <param name="name">The name of the environment variable.</param>
    /// <param name="defaultValue">The value to use if the variable is not set.</param>
    /// <returns>The base URL.</returns>
    /// <exception cref="InvalidOperationException">
    /// If the value is not an absolute URL.
    /// </exception>
    private static Uri GetUrl(string name, string defaultValue)
    {
        string value = GetOrDefault(name, defaultValue);

        if (!value.EndsWith('/'))
        {
            value += "/";
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? url))
        {
            throw new InvalidOperationException(
                $"The environment variable '{name}' must be an absolute URL."
            );
        }

        return url;
    }

    #endregion
}
