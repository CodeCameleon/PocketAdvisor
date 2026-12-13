using System.Net;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using PocketAdvisor.Enums;
using PocketAdvisor.Requests.Accounts;
using PocketAdvisor.Requests.Categories;
using PocketAdvisor.Requests.Items;
using PocketAdvisor.Requests.Transactions;
using PocketAdvisor.Requests.Users;
using PocketAdvisor.Responses.Accounts;
using PocketAdvisor.Responses.Categories;
using PocketAdvisor.Responses.Items;
using PocketAdvisor.Responses.Transactions;
using PocketAdvisor.Responses.Users;

namespace PocketAdvisor.IntegrationTests.Infrastructure;

/// <summary>
/// The steps the tests are built from. Everything goes through the
/// public HTTP API of the running image, as a client would do it.
/// </summary>
internal static class TestApi
{
    #region Constants

    /// <summary>
    /// The password of the test users. It meets every rule of the password validator.
    /// </summary>
    public const string Password = "Integration1!";

    /// <summary>
    /// A second valid password, for the password reset.
    /// </summary>
    public const string NewPassword = "Changed2@Password";

    /// <summary>
    /// The time a single request may take before the test fails.
    /// </summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    #endregion

    #region Properties

    /// <summary>
    /// A point in time one day before today, at 09:30 UTC,
    /// without sub-second parts, so it is stored exactly.
    /// </summary>
    private static DateTime Yesterday => DateTime.UtcNow.Date.AddDays(-1).AddHours(9).AddMinutes(30);

    #endregion

    #region CreateClient

    /// <summary>
    /// Creates an anonymous client of the API under test.<br />
    /// It keeps no cookies, so the session tests state exactly which refresh token cookie they send.
    /// </summary>
    /// <returns>The new client. The caller disposes it.</returns>
    public static HttpClient CreateClient()
    {
        return new(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false
        })
        {
            BaseAddress = TestSettings.ApiUrl,
            Timeout = RequestTimeout
        };
    }

    #endregion

    #region CreateMetricsClient

    /// <summary>
    /// Creates a client of the metrics port of the API under test, as Prometheus reaches it.
    /// </summary>
    /// <returns>The new client. The caller disposes it.</returns>
    public static HttpClient CreateMetricsClient()
    {
        return new(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false
        })
        {
            BaseAddress = TestSettings.MetricsUrl,
            Timeout = RequestTimeout
        };
    }

    #endregion

    #region NewEmail

    /// <summary>
    /// Creates an email address that no other test uses.
    /// </summary>
    /// <returns>The email address, in lower case.</returns>
    public static string NewEmail()
    {
        return $"user-{Guid.NewGuid():N}@integration.test";
    }

    #endregion

    #region NewName

    /// <summary>
    /// Creates a name that no other test uses, for the data that is
    /// shared between users, such as global categories.
    /// </summary>
    /// <param name="prefix">The readable part of the name.</param>
    /// <returns>The unique name.</returns>
    public static string NewName(string prefix)
    {
        return $"{prefix} {Guid.NewGuid():N}";
    }

    #endregion

    #region ExpectAsync

    /// <summary>
    /// Awaits the request, asserts the status code of its response and disposes the response.
    /// </summary>
    /// <param name="request">The request in flight.</param>
    /// <param name="expected">The expected status code.</param>
    public static async Task ExpectAsync(Task<HttpResponseMessage> request, HttpStatusCode expected)
    {
        using HttpResponseMessage response = await request;

        await HttpAssert.HasStatusAsync(response, expected);
    }

    #endregion

    #region GetAsync

    /// <summary>
    /// Sends a GET request, asserts that it succeeded and reads the body.
    /// </summary>
    /// <param name="client">The client to send the request with.</param>
    /// <param name="route">The endpoint.</param>
    /// <typeparam name="T">The type of the body.</typeparam>
    /// <returns>The body of the response.</returns>
    public static async Task<T> GetAsync<T>(HttpClient client, Uri route)
    {
        using HttpResponseMessage response = await client.GetAsync(route);

        await HttpAssert.HasStatusAsync(response, HttpStatusCode.OK);

        T? body = await response.Content.ReadFromJsonAsync<T>();

        return body ?? throw new InvalidOperationException($"GET {route} returned an empty body.");
    }

    #endregion

    #region Users and sessions

    /// <summary>
    /// Sends a registration request.
    /// </summary>
    /// <param name="client">The client to send the request with.</param>
    /// <param name="email">The email address to register.</param>
    /// <param name="password">The password, also sent as its confirmation.</param>
    /// <returns>The response. The caller disposes it.</returns>
    public static Task<HttpResponseMessage> RegisterAsync(HttpClient client,
        string email, string password = Password)
    {
        return client.PostAsJsonAsync(Routes.Users, new CreateUserRequest
        {
            Email = email,
            Password = password,
            ConfirmPassword = password
        });
    }

    /// <summary>
    /// Sends an email verification request with the given token.
    /// </summary>
    /// <param name="client">The client to send the request with.</param>
    /// <param name="token">The email verification token.</param>
    /// <returns>The response. The caller disposes it.</returns>
    public static Task<HttpResponseMessage> VerifyEmailAsync(HttpClient client, string token)
    {
        return client.PostAsJsonAsync(Routes.VerifyEmail, new VerifyEmailRequest
        {
            Token = token
        });
    }

    /// <summary>
    /// Sends a login request.
    /// </summary>
    /// <param name="client">The client to send the request with.</param>
    /// <param name="email">The email address of the user.</param>
    /// <param name="password">The password of the user.</param>
    /// <returns>The response. The caller disposes it.</returns>
    public static Task<HttpResponseMessage> LoginAsync(HttpClient client,
        string email, string password = Password)
    {
        return client.PostAsJsonAsync(Routes.Login, new LoginRequest
        {
            Email = email,
            Password = password
        });
    }

    /// <summary>
    /// Asserts that a login or refresh succeeded and reads
    /// the JSON Web Token and the refresh token cookie.
    /// </summary>
    /// <param name="response">The response of the login or refresh.</param>
    /// <returns>The JSON Web Token and the cookie.</returns>
    public static async Task<LoginResult> ReadLoginResultAsync(HttpResponseMessage response)
    {
        await HttpAssert.HasStatusAsync(response, HttpStatusCode.Created);

        LoginResponse? body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Microsoft.Net.Http.Headers.SetCookieHeaderValue? cookie = RefreshTokenCookie.Find(response);

        if (body is null || string.IsNullOrEmpty(body.JsonWebToken) || cookie is null)
        {
            throw new InvalidOperationException(
                "A successful login has to return a token and a refresh token cookie."
            );
        }

        return new(body.JsonWebToken, cookie);
    }

    /// <summary>
    /// Registers a new user with a client of its own, verifies its
    /// email address with the token of the email the API
    /// sent to the stub, and logs it in.
    /// </summary>
    /// <param name="role">The role of the user.</param>
    /// <returns>The logged-in user. The caller disposes it.</returns>
    public static async Task<TestUser> CreateUserAsync(EUserRole role = EUserRole.User)
    {
        HttpClient client = CreateClient();

        try
        {
            string email = NewEmail();

            await ExpectAsync(RegisterAsync(client, email), HttpStatusCode.Created);

            string token = await EmailStub.GetEmailVerificationTokenAsync(email);
            await ExpectAsync(VerifyEmailAsync(client, token), HttpStatusCode.NoContent);

            if (role != EUserRole.User)
            {
                await SetRoleAsync(email, role);
            }

            using HttpResponseMessage response = await LoginAsync(client, email);
            LoginResult login = await ReadLoginResultAsync(response);

            client.DefaultRequestHeaders.Authorization = new("Bearer", login.JsonWebToken);

            return new(client, email, login.CookieValue);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    #endregion

    #region Accounts, categories and items

    /// <summary>
    /// Creates an account for the user and reads it back from the list.
    /// </summary>
    /// <param name="user">The owner of the account.</param>
    /// <param name="name">The name of the account.</param>
    /// <param name="balance">The opening balance.</param>
    /// <param name="currencyCode">The currency of the account.</param>
    /// <returns>The created account, as the API lists it.</returns>
    public static async Task<AccountResponse> CreateAccountAsync(TestUser user,
        string name, decimal balance = 0m, ECurrencyCode currencyCode = ECurrencyCode.Huf)
    {
        await ExpectAsync(
            user.Client.PostAsJsonAsync(Routes.Accounts, new CreateAccountRequest
            {
                Name = name,
                Balance = balance,
                CurrencyCode = currencyCode
            }),
            HttpStatusCode.Created
        );

        List<AccountResponse> accounts = await GetAsync<List<AccountResponse>>(
            user.Client,
            Routes.Accounts
        );

        return accounts.Single(a => a.Name == name.Trim());
    }

    /// <summary>
    /// Creates a personal category for the user and reads it back from the list.
    /// </summary>
    /// <param name="user">The owner of the category.</param>
    /// <param name="name">The name of the category.</param>
    /// <returns>The created category, as the API lists it.</returns>
    public static async Task<CategoryResponse> CreatePersonalCategoryAsync(TestUser user, string name)
    {
        await ExpectAsync(
            user.Client.PostAsJsonAsync(Routes.PersonalCategories, new CreateCategoryRequest
            {
                Name = name
            }),
            HttpStatusCode.Created
        );

        return await FindCategoryAsync(user, name);
    }

    /// <summary>
    /// Creates a global category as an administrator and reads it back from the list.
    /// </summary>
    /// <param name="administrator">The administrator who creates the category.</param>
    /// <param name="name">The name of the category.</param>
    /// <returns>The created category, as the API lists it.</returns>
    public static async Task<CategoryResponse> CreateGlobalCategoryAsync(TestUser administrator, string name)
    {
        await ExpectAsync(
            administrator.Client.PostAsJsonAsync(Routes.GlobalCategories, new CreateCategoryRequest
            {
                Name = name
            }),
            HttpStatusCode.Created
        );

        return await FindCategoryAsync(administrator, name);
    }

    /// <summary>
    /// Creates an item for the user and reads it back from the list.
    /// </summary>
    /// <param name="user">The owner of the item.</param>
    /// <param name="name">The name of the item.</param>
    /// <param name="unitCategory">The kind of units the item is measured in.</param>
    /// <returns>The created item, as the API lists it.</returns>
    public static async Task<ItemResponse> CreateItemAsync(TestUser user, string name,
        EUnitCategory unitCategory = EUnitCategory.Uncategorized)
    {
        await ExpectAsync(
            user.Client.PostAsJsonAsync(Routes.Items, new CreateItemRequest
            {
                Name = name,
                UnitCategory = unitCategory
            }),
            HttpStatusCode.Created
        );

        List<ItemResponse> items = await GetAsync<List<ItemResponse>>(
            user.Client,
            Routes.Items
        );

        return items.Single(i => i.Name == name);
    }

    /// <summary>
    /// Finds the category with the given name among the categories visible to the user.
    /// </summary>
    /// <param name="user">The user whose categories are listed.</param>
    /// <param name="name">The name of the category.</param>
    /// <returns>The category.</returns>
    private static async Task<CategoryResponse> FindCategoryAsync(TestUser user, string name)
    {
        List<CategoryResponse> categories = await GetAsync<List<CategoryResponse>>(
            user.Client,
            Routes.Categories
        );

        return categories.Single(c => c.Name == name);
    }

    #endregion

    #region Transactions

    /// <summary>
    /// Creates a transaction item request.
    /// </summary>
    /// <param name="itemId">The identifier of the item.</param>
    /// <param name="totalPrice">The total price of the line.</param>
    /// <param name="amount">The amount bought.</param>
    /// <param name="unit">The unit of the amount.</param>
    /// <returns>The transaction item request.</returns>
    public static CreateTransactionItemRequest Line(Guid itemId, decimal totalPrice, decimal amount = 1m,
        EUnit unit = EUnit.Piece)
    {
        return new()
        {
            ItemId = itemId,
            TotalPrice = totalPrice,
            Amount = amount,
            Unit = unit
        };
    }

    /// <summary>
    /// Creates a transaction request that occurred yesterday.
    /// </summary>
    /// <param name="categoryId">The identifier of the category.</param>
    /// <param name="fromAccountId">The account the money leaves, or <see langword="null" />.</param>
    /// <param name="toAccountId">The account the money arrives on, or <see langword="null" />.</param>
    /// <param name="lines">The items of the transaction.</param>
    /// <returns>The transaction request.</returns>
    public static CreateTransactionRequest Transaction(Guid categoryId, Guid? fromAccountId,
        Guid? toAccountId, params CreateTransactionItemRequest[] lines)
    {
        return new()
        {
            OccurredAt = Yesterday,
            CategoryId = categoryId,
            FromAccountId = fromAccountId,
            ToAccountId = toAccountId,
            Items = [.. lines]
        };
    }

    /// <summary>
    /// Creates a transaction and reads it back from the list of its account.
    /// </summary>
    /// <param name="user">The owner of the accounts of the transaction.</param>
    /// <param name="request">The transaction to create.</param>
    /// <returns>The created transaction, as the API lists it.</returns>
    public static async Task<TransactionResponse> CreateTransactionAsync(TestUser user,
        CreateTransactionRequest request)
    {
        Guid accountId = request.FromAccountId ?? request.ToAccountId
            ?? throw new ArgumentException(@"The transaction needs an account.", nameof(request));

        List<TransactionResponse> before = await GetAsync<List<TransactionResponse>>(
            user.Client,
            Routes.TransactionsOfAccount(accountId)
        );

        await ExpectAsync(
            user.Client.PostAsJsonAsync(Routes.Transactions, request),
            HttpStatusCode.Created
        );

        List<TransactionResponse> after = await GetAsync<List<TransactionResponse>>(
            user.Client,
            Routes.TransactionsOfAccount(accountId)
        );

        return after.Single(t =>
            before.TrueForAll(b => b.Id != t.Id)
        );
    }

    #endregion

    #region SetRoleAsync

    /// <summary>
    /// Sets the role of a user directly in the database.
    /// </summary>
    /// <param name="email">The email address of the user.</param>
    /// <param name="role">The new role.</param>
    private static async Task SetRoleAsync(string email, EUserRole role)
    {
        int updated = await TestDatabase.QueryAsync(context =>
            context.Users.Where(u => u.Email == email).ExecuteUpdateAsync(setters =>
                setters.SetProperty(u => u.Role, role)
            )
        );

        Assert.That(updated, Is.EqualTo(1), $"The user '{email}' should exist.");
    }

    #endregion
}
