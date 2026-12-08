namespace PocketAdvisor.IntegrationTests.Infrastructure;

/// <summary>
/// A registered, verified and logged-in user, with a client that sends its JSON Web Token.
/// </summary>
internal sealed class TestUser
    : IDisposable
{
    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="TestUser" /> class.
    /// </summary>
    /// <param name="client">The client that sends the JSON Web Token of the user.</param>
    /// <param name="email">The email address of the user.</param>
    /// <param name="refreshCookie">The raw value of the refresh token cookie of the login.</param>
    public TestUser(HttpClient client, string email, string refreshCookie)
    {
        Client = client;
        Email = email;
        RefreshCookie = refreshCookie;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The client that sends the JSON Web Token of the user, from its own remote IP address.
    /// </summary>
    public HttpClient Client { get; }

    /// <summary>
    /// The email address of the user.
    /// </summary>
    public string Email { get; }

    /// <summary>
    /// The raw value of the refresh token cookie of the login.
    /// </summary>
    public string RefreshCookie { get; }

    #endregion

    #region Dispose

    /// <inheritdoc />
    public void Dispose()
    {
        Client.Dispose();
    }

    #endregion
}
