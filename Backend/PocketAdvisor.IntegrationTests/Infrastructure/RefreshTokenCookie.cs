using Microsoft.Net.Http.Headers;
using PocketAdvisor.WebApplication.Constants;

namespace PocketAdvisor.IntegrationTests.Infrastructure;

/// <summary>
/// Reads and sends the refresh token cookie by hand.<br />
/// The test clients do not keep cookies, so every test states exactly which refresh token it presents,
/// including an old one after a rotation or a logout.
/// </summary>
internal static class RefreshTokenCookie
{
    #region Find

    /// <summary>
    /// Finds the refresh token cookie that the response sets or deletes.
    /// </summary>
    /// <param name="response">The response of a session endpoint.</param>
    /// <returns>
    /// The parsed <c>Set-Cookie</c> header of the refresh
    /// token, or <see langword="null" />.
    /// </returns>
    public static SetCookieHeaderValue? Find(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues(HeaderNames.SetCookie, out IEnumerable<string>? values))
        {
            return null;
        }

        return SetCookieHeaderValue.ParseList(values.ToList()).FirstOrDefault(
            cookie => cookie.Name.Equals(CookieNames.RefreshToken, StringComparison.Ordinal)
        );
    }

    #endregion

    #region PostAsync

    /// <summary>
    /// Sends a POST request to a session endpoint with the given refresh token cookie.
    /// </summary>
    /// <param name="client">The client to send the request with.</param>
    /// <param name="route">The session endpoint.</param>
    /// <param name="cookieValue">
    /// The raw value of the cookie as the server set it, or <see langword="null" /> to send no cookie.
    /// </param>
    /// <returns>The response. The caller disposes it.</returns>
    public static async Task<HttpResponseMessage> PostAsync(HttpClient client, Uri route, string? cookieValue)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, route);

        if (cookieValue is not null)
        {
            request.Headers.Add(HeaderNames.Cookie, $"{CookieNames.RefreshToken}={cookieValue}");
        }

        return await client.SendAsync(request);
    }

    #endregion
}
