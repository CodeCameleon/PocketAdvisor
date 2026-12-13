using System.Globalization;
using PocketAdvisor.Enums;

namespace PocketAdvisor.IntegrationTests.Infrastructure;

/// <summary>
/// The relative addresses of the API endpoints, resolved against the base address of the client.
/// </summary>
internal static class Routes
{
    #region Fields

    /// <summary>
    /// The health check endpoint.
    /// </summary>
    public static readonly Uri Health = Relative("health");

    /// <summary>
    /// The liveness endpoint, which runs no health check.
    /// </summary>
    public static readonly Uri Liveness = Relative("health/live");

    /// <summary>
    /// The Prometheus scrape endpoint, which is only served on the metrics port.
    /// </summary>
    public static readonly Uri Metrics = Relative("metrics");

    /// <summary>
    /// The OpenAPI document, which is only served in Development.
    /// </summary>
    public static readonly Uri SwaggerDocument = Relative("swagger/v1/swagger.json");

    /// <summary>
    /// The registration endpoint.
    /// </summary>
    public static readonly Uri Users = Relative("api/users");

    /// <summary>
    /// The email verification endpoint.
    /// </summary>
    public static readonly Uri VerifyEmail = Relative("api/users/verify-email");

    /// <summary>
    /// The endpoint that sends a new email verification email.
    /// </summary>
    public static readonly Uri ResendVerification = Relative("api/users/resend-verification");

    /// <summary>
    /// The endpoint that sends a password reset email.
    /// </summary>
    public static readonly Uri ForgotPassword = Relative("api/users/forgot-password");

    /// <summary>
    /// The endpoint that resets the password with a password reset token.
    /// </summary>
    public static readonly Uri ResetPassword = Relative("api/users/reset-password");

    /// <summary>
    /// The login endpoint.
    /// </summary>
    public static readonly Uri Login = Relative("api/sessions/login");

    /// <summary>
    /// The endpoint that rotates the refresh token.
    /// </summary>
    public static readonly Uri Refresh = Relative("api/sessions/refresh");

    /// <summary>
    /// The logout endpoint.
    /// </summary>
    public static readonly Uri Logout = Relative("api/sessions/logout");

    /// <summary>
    /// The account collection.
    /// </summary>
    public static readonly Uri Accounts = Relative("api/accounts");

    /// <summary>
    /// The categories visible to the current user.
    /// </summary>
    public static readonly Uri Categories = Relative("api/categories");

    /// <summary>
    /// The personal category collection.
    /// </summary>
    public static readonly Uri PersonalCategories = Relative("api/categories/personal");

    /// <summary>
    /// The global category collection.
    /// </summary>
    public static readonly Uri GlobalCategories = Relative("api/categories/global");

    /// <summary>
    /// The item collection.
    /// </summary>
    public static readonly Uri Items = Relative("api/items");

    /// <summary>
    /// The transaction collection, without a filter.
    /// </summary>
    public static readonly Uri Transactions = Relative("api/transactions");

    #endregion

    #region Account

    /// <summary>
    /// Gets the address of an account.
    /// </summary>
    /// <param name="id">The identifier of the account.</param>
    /// <returns>The relative address.</returns>
    public static Uri Account(Guid id)
    {
        return Relative($"api/accounts/{id}");
    }

    /// <summary>
    /// Gets the address of the name of an account.
    /// </summary>
    /// <param name="id">The identifier of the account.</param>
    /// <returns>The relative address.</returns>
    public static Uri AccountName(Guid id)
    {
        return Relative($"api/accounts/{id}/name");
    }

    #endregion

    #region Category

    /// <summary>
    /// Gets the address of a personal category.
    /// </summary>
    /// <param name="id">The identifier of the category.</param>
    /// <returns>The relative address.</returns>
    public static Uri PersonalCategory(Guid id)
    {
        return Relative($"api/categories/personal/{id}");
    }

    /// <summary>
    /// Gets the address of the name of a personal category.
    /// </summary>
    /// <param name="id">The identifier of the category.</param>
    /// <returns>The relative address.</returns>
    public static Uri PersonalCategoryName(Guid id)
    {
        return Relative($"api/categories/personal/{id}/name");
    }

    /// <summary>
    /// Gets the address of a global category.
    /// </summary>
    /// <param name="id">The identifier of the category.</param>
    /// <returns>The relative address.</returns>
    public static Uri GlobalCategory(Guid id)
    {
        return Relative($"api/categories/global/{id}");
    }

    /// <summary>
    /// Gets the address of the name of a global category.
    /// </summary>
    /// <param name="id">The identifier of the category.</param>
    /// <returns>The relative address.</returns>
    public static Uri GlobalCategoryName(Guid id)
    {
        return Relative($"api/categories/global/{id}/name");
    }

    #endregion

    #region ExchangeRate

    /// <summary>
    /// Gets the address of the suggested exchange rate between two currencies on a date.
    /// </summary>
    /// <param name="from">The currency the amount is converted from.</param>
    /// <param name="to">The currency the amount is converted to.</param>
    /// <param name="date">The date for which the rate is needed.</param>
    /// <returns>The relative address.</returns>
    public static Uri ExchangeRate(ECurrencyCode from, ECurrencyCode to, DateOnly date)
    {
        return Relative(
            $"api/exchange-rates?from={(int)from}&to={(int)to}&date={date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}"
        );
    }

    #endregion

    #region Item

    /// <summary>
    /// Gets the address of an item.
    /// </summary>
    /// <param name="id">The identifier of the item.</param>
    /// <returns>The relative address.</returns>
    public static Uri Item(Guid id)
    {
        return Relative($"api/items/{id}");
    }

    /// <summary>
    /// Gets the address of the name of an item.
    /// </summary>
    /// <param name="id">The identifier of the item.</param>
    /// <returns>The relative address.</returns>
    public static Uri ItemName(Guid id)
    {
        return Relative($"api/items/{id}/name");
    }

    #endregion

    #region Transaction

    /// <summary>
    /// Gets the address of a transaction.
    /// </summary>
    /// <param name="id">The identifier of the transaction.</param>
    /// <returns>The relative address.</returns>
    public static Uri Transaction(Guid id)
    {
        return Relative($"api/transactions/{id}");
    }

    /// <summary>
    /// Gets the address of an item of a transaction.
    /// </summary>
    /// <param name="transactionId">The identifier of the transaction.</param>
    /// <param name="itemId">The identifier of the item.</param>
    /// <returns>The relative address.</returns>
    public static Uri TransactionItem(Guid transactionId, Guid itemId)
    {
        return Relative($"api/transactions/{transactionId}/items/{itemId}");
    }

    /// <summary>
    /// Gets the address of the transactions of an account.
    /// </summary>
    /// <param name="accountId">The identifier of the account.</param>
    /// <returns>The relative address.</returns>
    public static Uri TransactionsOfAccount(Guid accountId)
    {
        return Relative($"api/transactions?accountId={accountId}");
    }

    /// <summary>
    /// Gets the address of the transactions that contain an item.
    /// </summary>
    /// <param name="itemId">The identifier of the item.</param>
    /// <returns>The relative address.</returns>
    public static Uri TransactionsOfItem(Guid itemId)
    {
        return Relative($"api/transactions?itemId={itemId}");
    }

    #endregion

    #region Relative

    /// <summary>
    /// Creates a relative address.
    /// </summary>
    /// <param name="path">The path of the address, without a leading slash.</param>
    /// <returns>The relative address.</returns>
    private static Uri Relative(string path)
    {
        return new(path, UriKind.Relative);
    }

    #endregion
}
