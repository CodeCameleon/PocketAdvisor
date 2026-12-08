using System.Net;
using System.Text.Json;
using NUnit.Framework;

namespace PocketAdvisor.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions for the HTTP responses of the API. A failed assertion prints the request and the
/// response body, so the reason can be read from the test result without a rerun.
/// </summary>
internal static class HttpAssert
{
    #region Constants

    /// <summary>
    /// The media type of the problem details response (RFC 9457).
    /// </summary>
    private const string ProblemJson = "application/problem+json";

    #endregion

    #region HasErrorMessageAsync

    /// <summary>
    /// Asserts that the response is a 400 validation problem with the given message, under any key.
    /// Used for the errors that do not belong to a single request property.
    /// </summary>
    /// <param name="response">The response to check.</param>
    /// <param name="message">The expected message.</param>
    public static async Task HasErrorMessageAsync(HttpResponseMessage response, string message)
    {
        await HasStatusAsync(response, HttpStatusCode.BadRequest);

        using JsonDocument document = await ReadProblemDetailsAsync(response);
        List<string> messages = GetErrorMessages(document.RootElement, field: null);

        Assert.That(
            messages,
            Does.Contain(message),
            $"Unexpected errors: {document.RootElement}"
        );
    }

    #endregion

    #region HasProblemDetailsAsync

    /// <summary>
    /// Asserts that the response is a problem details response with the expected status code.
    /// </summary>
    /// <param name="response">The response to check.</param>
    /// <param name="expected">The expected status code, in the header and in the body.</param>
    public static async Task HasProblemDetailsAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        await HasStatusAsync(response, expected);

        using JsonDocument document = await ReadProblemDetailsAsync(response);

        Assert.That(
            document.RootElement.TryGetProperty("status", out JsonElement status)
                && status.GetInt32() == (int)expected,
            Is.True,
            $"The problem details should contain the status {(int)expected}: {document.RootElement}"
        );
    }

    #endregion

    #region HasStatusAsync

    /// <summary>
    /// Asserts that the response has the expected status code.
    /// </summary>
    /// <param name="response">The response to check.</param>
    /// <param name="expected">The expected status code.</param>
    public static async Task HasStatusAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        if (response.StatusCode == expected)
        {
            return;
        }

        string body = await response.Content.ReadAsStringAsync();

        Assert.Fail(
            $"Expected {(int)expected} {expected} from {response.RequestMessage?.Method} " +
            $"{response.RequestMessage?.RequestUri}, but got {(int)response.StatusCode} {response.StatusCode}. " +
            $"Body: {body}"
        );
    }

    #endregion

    #region HasValidationErrorAsync

    /// <summary>
    /// Asserts that the response is a 400 validation problem
    /// with the given message for the given field.
    /// </summary>
    /// <param name="response">The response to check.</param>
    /// <param name="field">The name of the request property the error belongs to.</param>
    /// <param name="message">
    /// The expected message, or <see langword="null" /> to accept any message.
    /// </param>
    public static async Task HasValidationErrorAsync(HttpResponseMessage response,
        string field, string? message = null)
    {
        await HasStatusAsync(response, HttpStatusCode.BadRequest);

        using JsonDocument document = await ReadProblemDetailsAsync(response);
        List<string> messages = GetErrorMessages(document.RootElement, field);

        Assert.That(
            messages,
            Is.Not.Empty,
            $"Expected an error for '{field}': {document.RootElement}"
        );

        if (message is not null)
        {
            Assert.That(
                messages,
                Does.Contain(message),
                $"Unexpected errors for '{field}': {document.RootElement}"
            );
        }
    }

    #endregion

    #region ReadProblemDetailsAsync

    /// <summary>
    /// Checks the media type of the response and parses its body.
    /// </summary>
    /// <param name="response">The response to read.</param>
    /// <returns>The parsed body. The caller disposes it.</returns>
    private static async Task<JsonDocument> ReadProblemDetailsAsync(HttpResponseMessage response)
    {
        Assert.That(
            response.Content.Headers.ContentType?.MediaType,
            Is.EqualTo(ProblemJson),
            "An error response should be a problem details document."
        );

        string body = await response.Content.ReadAsStringAsync();

        return JsonDocument.Parse(body);
    }

    #endregion

    #region GetErrorMessages

    /// <summary>
    /// Collects the messages of the <c>errors</c> object of a validation problem.
    /// </summary>
    /// <param name="root">The root of the problem details document.</param>
    /// <param name="field">
    /// The field to collect the messages of, or <see langword="null" /> for every field.
    /// </param>
    /// <returns>The messages found.</returns>
    private static List<string> GetErrorMessages(JsonElement root, string? field)
    {
        List<string> messages = [];

        if (!root.TryGetProperty("errors", out JsonElement errors) || errors.ValueKind != JsonValueKind.Object)
        {
            return messages;
        }

        foreach (JsonProperty property in errors.EnumerateObject())
        {
            if (field is not null && !string.Equals(property.Name, field, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (JsonElement message in property.Value.EnumerateArray())
            {
                messages.Add(message.GetString() ?? string.Empty);
            }
        }

        return messages;
    }

    #endregion
}
