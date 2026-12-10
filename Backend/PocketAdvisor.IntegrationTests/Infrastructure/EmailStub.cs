using System.Text.Json;

namespace PocketAdvisor.IntegrationTests.Infrastructure;

/// <summary>
/// Reads the emails that the API under test sent to the Resend stub (<c>.github/integration-tests/resend_stub.py</c>),
/// so the tests can follow the links of the emails the way a user would.
/// </summary>
internal static class EmailStub
{
    #region Constants

    /// <summary>
    /// The path of the email verification page in the links (<c>Frontend:EmailVerificationPath</c>).
    /// </summary>
    private const string EmailVerificationPath = "/auth/verify-email";

    /// <summary>
    /// The path of the password reset page in the links (<c>Frontend:PasswordResetPath</c>).
    /// </summary>
    private const string PasswordResetPath = "/auth/reset-password";

    /// <summary>
    /// The query part of a link that is followed by the token.
    /// </summary>
    private const string TokenQuery = "?token=";

    #endregion

    #region Fields

    /// <summary>
    /// The client of the stub, shared by every test.
    /// </summary>
    private static readonly HttpClient Client = new()
    {
        Timeout = TimeSpan.FromSeconds(30)
    };

    #endregion

    #region CountEmailVerificationEmailsAsync

    /// <summary>
    /// Counts the email verification emails sent to the given address.
    /// </summary>
    /// <param name="email">The email address.</param>
    /// <returns>The number of email verification emails.</returns>
    public static async Task<int> CountEmailVerificationEmailsAsync(string email)
    {
        List<string> links = await GetLinksAsync(email, EmailVerificationPath);

        return links.Count;
    }

    #endregion

    #region CountPasswordResetEmailsAsync

    /// <summary>
    /// Counts the password reset emails sent to the given address.
    /// </summary>
    /// <param name="email">The email address.</param>
    /// <returns>The number of password reset emails.</returns>
    public static async Task<int> CountPasswordResetEmailsAsync(string email)
    {
        List<string> links = await GetLinksAsync(email, PasswordResetPath);

        return links.Count;
    }

    #endregion

    #region GetEmailVerificationTokenAsync

    /// <summary>
    /// Gets the token of the last email verification email sent to the given address.
    /// </summary>
    /// <param name="email">The email address.</param>
    /// <returns>The plain token, as the frontend reads it from the link.</returns>
    public static Task<string> GetEmailVerificationTokenAsync(string email)
    {
        return GetLastTokenAsync(email, EmailVerificationPath);
    }

    #endregion

    #region GetPasswordResetTokenAsync

    /// <summary>
    /// Gets the token of the last password reset email sent to the given address.
    /// </summary>
    /// <param name="email">The email address.</param>
    /// <returns>The plain token, as the frontend reads it from the link.</returns>
    public static Task<string> GetPasswordResetTokenAsync(string email)
    {
        return GetLastTokenAsync(email, PasswordResetPath);
    }

    #endregion

    #region GetLastTokenAsync

    /// <summary>
    /// Gets the token of the last link with the given path sent to the given address.
    /// </summary>
    /// <param name="email">The email address.</param>
    /// <param name="linkPath">The path of the page the link opens.</param>
    /// <returns>The plain token of the link.</returns>
    /// <exception cref="InvalidOperationException">
    /// If no such email was sent to the address.
    /// </exception>
    private static async Task<string> GetLastTokenAsync(string email, string linkPath)
    {
        List<string> links = await GetLinksAsync(email, linkPath);

        if (links.Count == 0)
        {
            throw new InvalidOperationException($"No email with a '{linkPath}' link was sent to '{email}'.");
        }

        string link = links[^1];
        int start = link.IndexOf(TokenQuery, StringComparison.Ordinal) + TokenQuery.Length;

        return Uri.UnescapeDataString(link[start..]);
    }

    #endregion

    #region GetLinksAsync

    /// <summary>
    /// Gets the links with the given path from the emails sent to the given address, oldest first.
    /// </summary>
    /// <param name="email">The email address.</param>
    /// <param name="linkPath">The path of the page the links open.</param>
    /// <returns>One link per email that contains such a link.</returns>
    private static async Task<List<string>> GetLinksAsync(string email, string linkPath)
    {
        Uri address = new(TestSettings.EmailStubUrl, $"test/emails?to={Uri.EscapeDataString(email)}");

        using HttpResponseMessage response = await Client.GetAsync(address);
        response.EnsureSuccessStatusCode();

        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        List<string> links = [];

        foreach (JsonElement sent in document.RootElement.EnumerateArray())
        {
            string? link = FindLink(sent.GetProperty("message"), linkPath + TokenQuery);

            if (link is not null)
            {
                links.Add(link);
            }
        }

        return links;
    }

    #endregion

    #region FindLink

    /// <summary>
    /// Finds the first string in the message that contains the given text. The link is a template variable
    /// of the message; searching the whole message keeps the tests independent of the request format of the SDK.
    /// </summary>
    /// <param name="element">The part of the message to search.</param>
    /// <param name="text">The text the link contains.</param>
    /// <returns>The link, or <see langword="null" /> if there is none.</returns>
    private static string? FindLink(JsonElement element, string text)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                string? value = element.GetString();
                return value is not null && value.Contains(text, StringComparison.Ordinal) ? value : null;

            case JsonValueKind.Object:
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    string? found = FindLink(property.Value, text);

                    if (found is not null)
                    {
                        return found;
                    }
                }

                return null;

            case JsonValueKind.Array:
                foreach (JsonElement item in element.EnumerateArray())
                {
                    string? found = FindLink(item, text);

                    if (found is not null)
                    {
                        return found;
                    }
                }

                return null;

            default:
                return null;
        }
    }

    #endregion
}
