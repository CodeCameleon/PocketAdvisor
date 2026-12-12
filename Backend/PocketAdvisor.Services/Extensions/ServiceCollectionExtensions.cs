using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PocketAdvisor.Services.Clients.Implementations;
using PocketAdvisor.Services.Clients.Interfaces;
using PocketAdvisor.Services.Configurations;
using PocketAdvisor.Services.Implementations;
using PocketAdvisor.Services.Interfaces;
using Resend;

namespace PocketAdvisor.Services.Extensions;

/// <summary>
/// The extension methods for the <see cref="IServiceCollection" /> interface.
/// </summary>
public static class ServiceCollectionExtensions
{
    #region AddServices

    /// <summary>
    /// Adds the services to the service collection.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The configuration instance.</param>
    public static void AddServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ExchangeRatesOptions>(configuration);
        services.AddOptions<FrontendOptions>(configuration);
        services.AddOptions<JsonWebTokenOptions>(configuration);
        services.AddOptions<TokenExpirationsOptions>(configuration);
        services.AddOptions<TokenSecretsOptions>(configuration);

        services.AddSingleton(TimeProvider.System);

        services.AddScoped<IEmailClient, ResendEmailClient>();
        services.AddHttpClient<IExchangeRateClient, FrankfurterExchangeRateClient>((serviceProvider, httpClient) =>
        {
            ExchangeRatesOptions options = serviceProvider.GetRequiredService<IOptions<ExchangeRatesOptions>>().Value;

            string apiUrl = options.ApiUrl.EndsWith('/')
                ? options.ApiUrl
                : options.ApiUrl + "/";

            httpClient.BaseAddress = new(apiUrl, UriKind.Absolute);
            httpClient.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        });

        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IExchangeRateService, ExchangeRateService>();
        services.AddScoped<IItemService, ItemService>();
        services.AddScoped<ITransactionService, TransactionService>();
        services.AddScoped<IUserService, UserService>();
    }

    #endregion

    #region AddResendClient

    /// <summary>
    /// Adds the Resend client to the service collection.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="apiKey">The api key for the Resend email service.</param>
    /// <param name="apiUrl">
    /// The base URL of the Resend API.
    /// If it is not provided, the default URL will be used.
    /// </param>
    public static void AddResendClient(this IServiceCollection services, string apiKey,
        Uri? apiUrl = null)
    {
        services.AddHttpClient<ResendClient>();
        services.Configure<ResendClientOptions>(options =>
        {
            options.ApiToken = apiKey;

            if (apiUrl is not null)
            {
                options.ApiUrl = apiUrl.AbsoluteUri;
            }
        });
        services.AddTransient<IResend, ResendClient>();
    }

    #endregion

    #region AddOptions

    /// <summary>
    /// Adds the options of the given type to the service collection.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The configuration instance.</param>
    /// <typeparam name="T">The type of the configuration options.</typeparam>
    private static void AddOptions<T>(this IServiceCollection services, IConfiguration configuration)
        where T : class, IBaseOptions
    {
        services.AddOptions<T>()
            .Bind(configuration.GetSection(T.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
    }

    #endregion
}
