using System.Net;
using System.Text;

namespace PocketAdvisor.UnitTests.Fakes;

/// <summary>
/// The replacement of the HTTP message handler for unit testing purposes, which answers
/// every request with the configured response and records the requested URLs.
/// </summary>
internal sealed class FakeHttpMessageHandler
    : HttpMessageHandler
{
    #region Fields

    /// <summary>
    /// The field containing the requested URLs, in the order of the requests.
    /// </summary>
    private readonly List<Uri?> _requestUris = [];

    #endregion

    #region Properties

    /// <summary>
    /// The status code of the responses.
    /// </summary>
    public HttpStatusCode StatusCode { get; set; } = HttpStatusCode.OK;

    /// <summary>
    /// The body of the responses.
    /// </summary>
    public string Body { get; set; } = "{}";

    /// <summary>
    /// The requested URLs, in the order of the requests.
    /// </summary>
    public IReadOnlyList<Uri?> RequestUris => _requestUris;

    #endregion

    #region SendAsync

    /// <inheritdoc />
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        _requestUris.Add(request.RequestUri);

        HttpResponseMessage response = new(StatusCode)
        {
            Content = new StringContent(Body, Encoding.UTF8, "application/json")
        };

        return Task.FromResult(response);
    }

    #endregion
}
