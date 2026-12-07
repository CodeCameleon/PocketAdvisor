using System.Globalization;
using System.Resources;
using PocketAdvisor.Requests.Accounts;
using PocketAdvisor.Services.Implementations;

namespace PocketAdvisor.IntegrationTests.Infrastructure;

/// <summary>
/// Reads the user-facing validation messages from the resource files of the application,
/// so the tests compare against the same text the API returns.
/// </summary>
internal static class Messages
{
    #region Fields

    /// <summary>
    /// The resource manager for the request validators.
    /// </summary>
    private static readonly ResourceManager RequestMessages = new(
        "PocketAdvisor.Requests.Resources.ValidationMessages",
        typeof(CreateAccountRequestValidator).Assembly
    );

    /// <summary>
    /// The resource manager for the services.
    /// </summary>
    private static readonly ResourceManager ServiceMessages = new(
        "PocketAdvisor.Services.Resources.ValidationMessages",
        typeof(AccountService).Assembly
    );

    #endregion

    #region Request

    /// <summary>
    /// Gets a message of the request validators.
    /// </summary>
    /// <param name="name">The name of the resource.</param>
    /// <returns>The message text.</returns>
    public static string Request(string name)
    {
        return Get(RequestMessages, name);
    }

    #endregion

    #region Service

    /// <summary>
    /// Gets a message of the services.
    /// </summary>
    /// <param name="name">The name of the resource.</param>
    /// <returns>The message text.</returns>
    public static string Service(string name)
    {
        return Get(ServiceMessages, name);
    }

    #endregion

    #region Get

    /// <summary>
    /// Gets a message from the specified resource manager.
    /// </summary>
    /// <param name="resourceManager">The resource manager.</param>
    /// <param name="name">The name of the resource.</param>
    /// <returns>The message text.</returns>
    /// <exception cref="InvalidOperationException">
    /// If the resource does not exist in the resource manager.
    /// </exception>
    private static string Get(ResourceManager resourceManager, string name)
    {
        return resourceManager.GetString(name, CultureInfo.CurrentUICulture)
               ?? throw new InvalidOperationException($"The '{name}' validation message does not exist.");
    }

    #endregion
}
