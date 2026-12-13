using System.Globalization;
using System.Text;

namespace PocketAdvisor.WebApplication.Extensions;

/// <summary>
/// The extension methods for the <see cref="IConfiguration" /> interface.
/// </summary>
public static class ConfigurationExtensions
{
    #region Constants

    /// <summary>
    /// The name of the JWT audience in the configuration.
    /// </summary>
    private const string Audience = "Audience";

    /// <summary>
    /// The name of the request limit for the authentication endpoints in the configuration.
    /// </summary>
    private const string AuthenticationPermitLimit = "AuthenticationPermitLimit";

    /// <summary>
    /// The name of the api key for the Resend service in the configuration.
    /// </summary>
    private const string ApiKey = "ApiKey";

    /// <summary>
    /// The name of the base URL of the Resend API in the configuration.
    /// </summary>
    private const string ApiUrl = "ApiUrl";

    /// <summary>
    /// The name of the frontend base URL in the configuration.
    /// </summary>
    private const string BaseUrl = "BaseUrl";

    /// <summary>
    /// The character used to separate configuration keys.
    /// </summary>
    private const char Colon = ':';

    /// <summary>
    /// The name of the section that contains database connection strings in the configuration.
    /// </summary>
    private const string ConnectionStrings = "ConnectionStrings";

    /// <summary>
    /// The name of the default database name in the configuration.
    /// </summary>
    private const string DefaultDatabase = "DefaultDatabase";

    /// <summary>
    /// The name of the default database host in the configuration.
    /// </summary>
    private const string DefaultHost = "DefaultHost";

    /// <summary>
    /// The name of the default database password in the configuration.
    /// </summary>
    private const string DefaultPassword = "DefaultPassword";

    /// <summary>
    /// The name of the default database port in the configuration.
    /// </summary>
    private const string DefaultPort = "DefaultPort";

    /// <summary>
    /// The name of the default database username in the configuration.
    /// </summary>
    private const string DefaultUsername = "DefaultUsername";

    /// <summary>
    /// The name of the section that contains the frontend settings in the configuration.
    /// </summary>
    private const string Frontend = "Frontend";

    /// <summary>
    /// The name of the JWT issuer in the configuration.
    /// </summary>
    private const string Issuer = "Issuer";

    /// <summary>
    /// The name of the JWT secret in the configuration.
    /// </summary>
    private const string JsonWeb = "JsonWeb";

    /// <summary>
    /// The name of the section that contains JWT settings in the configuration.
    /// </summary>
    private const string JsonWebToken = "JsonWebToken";

    /// <summary>
    /// The name of the key file path for the secure store in the configuration.
    /// </summary>
    private const string KeyFilePath = "KeyFilePath";

    /// <summary>
    /// The name of the port that serves the metrics in the configuration.
    /// </summary>
    private const string MetricsPort = "MetricsPort";

    /// <summary>
    /// The name of the section that contains the rate limiting settings in the configuration.
    /// </summary>
    private const string RateLimiting = "RateLimiting";

    /// <summary>
    /// The name of the request limit for the token refresh endpoint in the configuration.
    /// </summary>
    private const string RefreshPermitLimit = "RefreshPermitLimit";

    /// <summary>
    /// The name of the section that contains the Resend settings in the configuration.
    /// </summary>
    private const string Resend = "Resend";

    /// <summary>
    /// The name of the section that contains secure store settings in the configuration.
    /// </summary>
    private const string SecureStore = "SecureStore";

    /// <summary>
    /// The name of the secure store path in the configuration.
    /// </summary>
    private const string StorePath = "StorePath";

    /// <summary>
    /// The name of the section that contains the telemetry settings in the configuration.
    /// </summary>
    private const string Telemetry = "Telemetry";

    /// <summary>
    /// The name of the section that contains token secrets in the configuration.
    /// </summary>
    private const string TokenSecrets = "TokenSecrets";

    /// <summary>
    /// The name of the length of the rate limiting window in the configuration.
    /// </summary>
    private const string WindowSeconds = "WindowSeconds";

    /// <summary>
    /// The template for the database connection string, parsed once for repeated use.
    /// </summary>
    private static readonly CompositeFormat ConnectionStringTemplate = CompositeFormat.Parse(
        "Host={0};Port={1};Database={2};Username={3};Password={4}"
    );

    /// <summary>
    /// The message template used for missing configuration keys, parsed once for repeated use.
    /// </summary>
    private static readonly CompositeFormat KeyNotFoundMessageTemplate = CompositeFormat.Parse(
        "The required configuration key '{0}' is missing or empty."
    );

    /// <summary>
    /// The message template used for configuration keys whose value is not an absolute HTTP or HTTPS URL,
    /// parsed once for repeated use.
    /// </summary>
    private static readonly CompositeFormat NotAbsoluteHttpUrlMessageTemplate = CompositeFormat.Parse(
        "The configuration key '{0}' must be an absolute HTTP or HTTPS URL."
    );

    /// <summary>
    /// The message template used for configuration keys whose value is not a positive integer,
    /// parsed once for repeated use.
    /// </summary>
    private static readonly CompositeFormat NotPositiveIntegerMessageTemplate = CompositeFormat.Parse(
        "The configuration key '{0}' must be a positive integer."
    );

    #endregion

    #region GetDefaultConnectionString

    /// <summary>
    /// Gets the default database connection string from the configuration.
    /// </summary>
    /// <param name="configuration">The configuration instance.</param>
    /// <returns>The default database connection string.</returns>
    /// <exception cref="InvalidOperationException">
    /// If any required part of the connection string is missing from the configuration.
    /// </exception>
    public static string GetDefaultConnectionString(this IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection(ConnectionStrings);

        string? host = section.GetValue<string>(DefaultHost);
        if (string.IsNullOrWhiteSpace(host))
        {
            throw CreateInvalidOperationException(ConnectionStrings, DefaultHost);
        }

        string? port = section.GetValue<string>(DefaultPort);
        if (string.IsNullOrWhiteSpace(port))
        {
            throw CreateInvalidOperationException(ConnectionStrings, DefaultPort);
        }

        string? database = section.GetValue<string>(DefaultDatabase);
        if (string.IsNullOrWhiteSpace(database))
        {
            throw CreateInvalidOperationException(ConnectionStrings, DefaultDatabase);
        }

        string? username = section.GetValue<string>(DefaultUsername);
        if (string.IsNullOrWhiteSpace(username))
        {
            throw CreateInvalidOperationException(ConnectionStrings, DefaultUsername);
        }

        string? password = section.GetValue<string>(DefaultPassword);
        if (string.IsNullOrWhiteSpace(password))
        {
            throw CreateInvalidOperationException(ConnectionStrings, DefaultPassword);
        }

        return string.Format(
            CultureInfo.InvariantCulture,
            ConnectionStringTemplate,
            host,
            port,
            database,
            username,
            password
        );
    }

    #endregion

    #region GetFrontendBaseUrl

    /// <summary>
    /// Gets the frontend base URL from the configuration.
    /// </summary>
    /// <param name="configuration">The configuration instance.</param>
    /// <returns>The frontend base URL.</returns>
    /// <exception cref="InvalidOperationException">
    /// If the frontend base URL is not found in the configuration.
    /// </exception>
    public static string GetFrontendBaseUrl(this IConfiguration configuration)
    {
        string? baseUrl = configuration.GetSection(Frontend).GetValue<string>(BaseUrl);

        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            throw CreateInvalidOperationException(Frontend, BaseUrl);
        }

        return baseUrl;
    }

    #endregion

    #region GetJwtAudience

    /// <summary>
    /// Gets the JWT audience from the configuration.
    /// </summary>
    /// <param name="configuration">The configuration instance.</param>
    /// <returns>The JWT audience.</returns>
    /// <exception cref="InvalidOperationException">
    /// If the JWT audience is not found in the configuration.
    /// </exception>
    public static string GetJwtAudience(this IConfiguration configuration)
    {
        string? audience = configuration.GetSection(JsonWebToken).GetValue<string>(Audience);

        if (string.IsNullOrWhiteSpace(audience))
        {
            throw CreateInvalidOperationException(JsonWebToken, Audience);
        }

        return audience;
    }

    #endregion

    #region GetJwtIssuer

    /// <summary>
    /// Gets the JWT issuer from the configuration.
    /// </summary>
    /// <param name="configuration">The configuration instance.</param>
    /// <returns>The JWT issuer.</returns>
    /// <exception cref="InvalidOperationException">
    /// If the JWT issuer is not found in the configuration.
    /// </exception>
    public static string GetJwtIssuer(this IConfiguration configuration)
    {
        string? issuer = configuration.GetSection(JsonWebToken).GetValue<string>(Issuer);

        if (string.IsNullOrWhiteSpace(issuer))
        {
            throw CreateInvalidOperationException(JsonWebToken, Issuer);
        }

        return issuer;
    }

    #endregion

    #region GetJwtSigningSecret

    /// <summary>
    /// Gets the JWT signing secret from the configuration.
    /// </summary>
    /// <param name="configuration">The configuration instance.</param>
    /// <returns>The JWT signing secret.</returns>
    /// <exception cref="InvalidOperationException">
    /// If the JWT signing secret is not found in the configuration.
    /// </exception>
    public static string GetJwtSigningSecret(this IConfiguration configuration)
    {
        string? secret = configuration.GetSection(TokenSecrets).GetValue<string>(JsonWeb);

        if (string.IsNullOrWhiteSpace(secret))
        {
            throw CreateInvalidOperationException(TokenSecrets, JsonWeb);
        }

        return secret;
    }

    #endregion

    #region GetRateLimitingAuthenticationPermitLimit

    /// <summary>
    /// Gets the number of requests allowed on the authentication endpoints
    /// within a single rate limiting window from the configuration.
    /// </summary>
    /// <param name="configuration">The configuration instance.</param>
    /// <returns>The request limit of the authentication endpoints.</returns>
    /// <exception cref="InvalidOperationException">
    /// If the request limit is not found in the configuration, or it is not a positive integer.
    /// </exception>
    public static int GetRateLimitingAuthenticationPermitLimit(this IConfiguration configuration)
    {
        return configuration.GetRequiredPositiveInt32(RateLimiting, AuthenticationPermitLimit);
    }

    #endregion

    #region GetRateLimitingRefreshPermitLimit

    /// <summary>
    /// Gets the number of requests allowed on the token refresh endpoint
    /// within a single rate limiting window from the configuration.
    /// </summary>
    /// <param name="configuration">The configuration instance.</param>
    /// <returns>The request limit of the token refresh endpoint.</returns>
    /// <exception cref="InvalidOperationException">
    /// If the request limit is not found in the configuration, or it is not a positive integer.
    /// </exception>
    public static int GetRateLimitingRefreshPermitLimit(this IConfiguration configuration)
    {
        return configuration.GetRequiredPositiveInt32(RateLimiting, RefreshPermitLimit);
    }

    #endregion

    #region GetRateLimitingWindowSeconds

    /// <summary>
    /// Gets the length of the rate limiting window in seconds from the configuration.
    /// </summary>
    /// <param name="configuration">The configuration instance.</param>
    /// <returns>The length of the rate limiting window in seconds.</returns>
    /// <exception cref="InvalidOperationException">
    /// If the window length is not found in the configuration, or it is not a positive integer.
    /// </exception>
    public static int GetRateLimitingWindowSeconds(this IConfiguration configuration)
    {
        return configuration.GetRequiredPositiveInt32(RateLimiting, WindowSeconds);
    }

    #endregion

    #region GetResendApiKey

    /// <summary>
    /// Gets the api key for the Resend service from the configuration.
    /// </summary>
    /// <param name="configuration">The configuration instance.</param>
    /// <returns>The api key for the Resend service.</returns>
    /// <exception cref="InvalidOperationException">
    /// If the api key for the Resend service is not found in the configuration.
    /// </exception>
    public static string GetResendApiKey(this IConfiguration configuration)
    {
        string? apiKey = configuration.GetSection(Resend).GetValue<string>(ApiKey);

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw CreateInvalidOperationException(Resend, ApiKey);
        }

        return apiKey;
    }

    #endregion

    #region GetResendApiUrl

    /// <summary>
    /// Gets the base URL of the Resend API from the configuration.
    /// </summary>
    /// <param name="configuration">The configuration instance.</param>
    /// <returns>
    /// The base URL of the Resend API, or <see langword="null" /> if it is not set.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// If the value is set, but it is not an absolute HTTP or HTTPS URL.
    /// </exception>
    public static Uri? GetResendApiUrl(this IConfiguration configuration)
    {
        string? apiUrl = configuration.GetSection(Resend).GetValue<string>(ApiUrl);

        if (string.IsNullOrWhiteSpace(apiUrl))
        {
            return null;
        }

        if (!Uri.TryCreate(apiUrl, UriKind.Absolute, out Uri? uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            string message = string.Format(
                CultureInfo.InvariantCulture,
                NotAbsoluteHttpUrlMessageTemplate,
                string.Join(Colon, Resend, ApiUrl)
            );

            throw new InvalidOperationException(message);
        }

        return uri;
    }

    #endregion

    #region GetSecureStoreKeyFilePath

    /// <summary>
    /// Gets the path of the key file for the secure store from the configuration.
    /// </summary>
    /// <param name="configuration">The configuration instance.</param>
    /// <returns>The key file path for the secure store.</returns>
    /// <exception cref="InvalidOperationException">
    /// If the key file path for the secure store is not found in the configuration.
    /// </exception>
    public static string GetSecureStoreKeyFilePath(this IConfiguration configuration)
    {
        string? keyFilePath = configuration.GetSection(SecureStore).GetValue<string>(KeyFilePath);

        if (string.IsNullOrWhiteSpace(keyFilePath))
        {
            throw CreateInvalidOperationException(SecureStore, KeyFilePath);
        }

        return keyFilePath;
    }

    #endregion

    #region GetSecureStorePath

    /// <summary>
    /// Gets the path of the secure store from the configuration.
    /// </summary>
    /// <param name="configuration">The configuration instance.</param>
    /// <returns>The secure store file path.</returns>
    /// <exception cref="InvalidOperationException">
    /// If the secure store path is not found in the configuration.
    /// </exception>
    public static string GetSecureStorePath(this IConfiguration configuration)
    {
        string? secureStorePath = configuration.GetSection(SecureStore).GetValue<string>(StorePath);

        if (string.IsNullOrWhiteSpace(secureStorePath))
        {
            throw CreateInvalidOperationException(SecureStore, StorePath);
        }

        return secureStorePath;
    }

    #endregion

    #region GetTelemetryMetricsPort

    /// <summary>
    /// Gets the port that serves the metrics from the configuration.
    /// </summary>
    /// <param name="configuration">The configuration instance.</param>
    /// <returns>The port that serves the metrics.</returns>
    /// <exception cref="InvalidOperationException">
    /// If the port is not found in the configuration, or it is not a positive integer.
    /// </exception>
    public static int GetTelemetryMetricsPort(this IConfiguration configuration)
    {
        return configuration.GetRequiredPositiveInt32(Telemetry, MetricsPort);
    }

    #endregion

    #region CreateInvalidOperationException

    /// <summary>
    /// Initializes a new instance of the <see cref="InvalidOperationException" /> for the missing key.
    /// </summary>
    /// <param name="keys">The names of the configuration keys that are not found.</param>
    /// <returns>The exception instance ready to be thrown.</returns>
    private static InvalidOperationException CreateInvalidOperationException(params string[] keys)
    {
        string message = string.Format(
            CultureInfo.InvariantCulture,
            KeyNotFoundMessageTemplate,
            string.Join(Colon, keys)
        );

        return new(message);
    }

    #endregion

    #region GetRequiredPositiveInt32

    /// <summary>
    /// Gets the positive integer value of the given key from the given configuration section.
    /// </summary>
    /// <param name="configuration">The configuration instance.</param>
    /// <param name="sectionName">The name of the section that contains the key.</param>
    /// <param name="key">The name of the key to read.</param>
    /// <returns>The value of the configuration key.</returns>
    /// <exception cref="InvalidOperationException">
    /// If the key is not found in the configuration, or it is not a positive integer.
    /// </exception>
    private static int GetRequiredPositiveInt32(this IConfiguration configuration, string sectionName, string key)
    {
        int? value = configuration.GetSection(sectionName).GetValue<int?>(key);

        if (value is null)
        {
            throw CreateInvalidOperationException(sectionName, key);
        }

        if (value <= 0)
        {
            string message = string.Format(
                CultureInfo.InvariantCulture,
                NotPositiveIntegerMessageTemplate,
                string.Join(Colon, sectionName, key)
            );

            throw new InvalidOperationException(message);
        }

        return value.Value;
    }

    #endregion
}
