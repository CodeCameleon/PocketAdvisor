using Microsoft.Net.Http.Headers;

namespace PocketAdvisor.IntegrationTests.Infrastructure;

/// <summary>
/// The result of a successful login or refresh.
/// </summary>
/// <param name="JsonWebToken">The JSON Web Token returned in the body.</param>
/// <param name="Cookie">The parsed <c>Set-Cookie</c> header of the refresh token.</param>
internal sealed record LoginResult(string JsonWebToken, SetCookieHeaderValue Cookie)
{
    #region Properties

    /// <summary>
    /// The raw value of the refresh token cookie, as it has to be sent back.
    /// </summary>
    public string CookieValue => Cookie.Value.ToString();

    #endregion
}
