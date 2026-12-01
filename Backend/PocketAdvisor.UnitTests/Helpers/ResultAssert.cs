using FluentResults;
using NUnit.Framework;
using PocketAdvisor.Services.Constants;

namespace PocketAdvisor.UnitTests.Helpers;

/// <summary>
/// Assertions for the <see cref="FluentResults.Result" /> objects returned by the services.
/// </summary>
internal static class ResultAssert
{
    #region HasError

    /// <summary>
    /// Asserts that the result failed with the given message for the given property.
    /// </summary>
    /// <param name="result">The result to check.</param>
    /// <param name="propertyName">The property the error must belong to.</param>
    /// <param name="message">The expected error message.</param>
    public static void HasError(IResultBase result, string propertyName, string message)
    {
        Assert.That(result.IsFailed, Is.True, "The result should have failed.");

        bool found = result.Errors.Any(e =>
            e.Message == message &&
            e.Metadata.TryGetValue(ErrorMetadataKeys.PropertyName, out object? property) &&
            Equals(property, propertyName)
        );

        Assert.That(
            found,
            Is.True,
            $"Expected the error '{message}' for '{propertyName}', but got: {Describe(result)}"
        );
    }

    #endregion

    #region HasGeneralError

    /// <summary>
    /// Asserts that the result failed with the given message that belongs to no property.
    /// </summary>
    /// <param name="result">The result to check.</param>
    /// <param name="message">The expected error message.</param>
    public static void HasGeneralError(IResultBase result, string message)
    {
        Assert.That(result.IsFailed, Is.True, "The result should have failed.");

        bool found = result.Errors.Any(e =>
            e.Message == message &&
            !e.Metadata.ContainsKey(ErrorMetadataKeys.PropertyName)
        );

        Assert.That(
            found,
            Is.True,
            $"Expected the general error '{message}', but got: {Describe(result)}"
        );
    }

    #endregion

    #region IsNotFound

    /// <summary>
    /// Asserts that the result failed because the requested resource does not exist (HTTP 404).
    /// </summary>
    /// <param name="result">The result to check.</param>
    public static void IsNotFound(IResultBase result)
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.IsFailed, Is.True, "The result should have failed.");

            Assert.That(
                result.Errors.Any(e => e.Metadata.ContainsKey(ErrorMetadataKeys.NotFound)),
                Is.True,
                $"Expected a not found error, but got: {Describe(result)}"
            );
        }
    }

    #endregion

    #region IsConflict

    /// <summary>
    /// Asserts that the result failed because the request conflicts with the current state (HTTP 409).
    /// </summary>
    /// <param name="result">The result to check.</param>
    public static void IsConflict(IResultBase result)
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.IsFailed, Is.True, "The result should have failed.");

            Assert.That(
                result.Errors.Any(e => e.Metadata.ContainsKey(ErrorMetadataKeys.Conflict)),
                Is.True,
                $"Expected a conflict error, but got: {Describe(result)}"
            );
        }
    }

    #endregion

    #region IsSuccess

    /// <summary>
    /// Asserts that the result succeeded, and shows the errors if it did not.
    /// </summary>
    /// <param name="result">The result to check.</param>
    public static void IsSuccess(IResultBase result)
    {
        Assert.That(result.IsSuccess, Is.True, $"Expected success, but got: {Describe(result)}");
    }

    #endregion

    #region Describe

    /// <summary>
    /// Describes the result for error messages.
    /// </summary>
    /// <param name="result">The result to describe.</param>
    /// <returns>The description of the result.</returns>
    private static string Describe(IResultBase result)
    {
        if (result.IsSuccess)
        {
            return "a successful result";
        }

        return string.Join("; ", result.Errors.Select(e =>
            $"'{e.Message}' [{string.Join(", ", e.Metadata.Select(m => $"{m.Key}={m.Value}"))}]"
        ));
    }

    #endregion
}
