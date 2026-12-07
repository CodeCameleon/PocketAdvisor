using System.Net;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using PocketAdvisor.Enums;
using PocketAdvisor.IntegrationTests.Infrastructure;
using PocketAdvisor.Requests.Transactions;
using PocketAdvisor.Responses.Accounts;
using PocketAdvisor.Responses.Categories;
using PocketAdvisor.Responses.Items;
using PocketAdvisor.Responses.Transactions;

namespace PocketAdvisor.IntegrationTests.Api;

[TestFixture]
public sealed class TransactionTests
{
    /// <summary>
    /// The data a transaction of a user needs.
    /// </summary>
    /// <param name="Account">The account of the user.</param>
    /// <param name="Category">A personal category of the user.</param>
    /// <param name="Apples">An item measured by mass.</param>
    /// <param name="Bread">An item counted in pieces.</param>
    private sealed record Ledger(AccountResponse Account, CategoryResponse Category,
        ItemResponse Apples, ItemResponse Bread);

    /// <summary>
    /// Creates an account, a category and two items for the user.
    /// </summary>
    /// <param name="user">The owner of the data.</param>
    /// <returns>The created data.</returns>
    private static async Task<Ledger> CreateLedgerAsync(TestUser user)
    {
        return new(
            await TestApi.CreateAccountAsync(user, "Bank", 10_000m),
            await TestApi.CreatePersonalCategoryAsync(user, "Groceries"),
            await TestApi.CreateItemAsync(user, "Apples", EUnitCategory.Mass),
            await TestApi.CreateItemAsync(user, "Bread")
        );
    }

    /// <summary>
    /// Lists the transactions of an account.
    /// </summary>
    /// <param name="user">The owner of the account.</param>
    /// <param name="accountId">The identifier of the account.</param>
    /// <returns>The transactions of the account.</returns>
    private static Task<List<TransactionResponse>> GetTransactionsOfAccountAsync(TestUser user,
        Guid accountId)
    {
        return TestApi.GetAsync<List<TransactionResponse>>(
            user.Client,
            Routes.TransactionsOfAccount(accountId)
        );
    }

    [Test]
    public async Task ATransactionIsStoredWithItsItemsQuantitiesAndPricesExactly()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        Ledger ledger = await CreateLedgerAsync(user);
        CreateTransactionRequest request = TestApi.Transaction(
            ledger.Category.Id,
            ledger.Account.Id,
            null,
            TestApi.Line(ledger.Apples.Id, 899.99m, 1.255m, EUnit.Kilogram),
            TestApi.Line(ledger.Bread.Id, 1200m, 2m)
        );

        TransactionResponse stored = await TestApi.CreateTransactionAsync(user, request);

        TransactionItemResponse apples = stored.Items
            .Single(i => i.ItemId == ledger.Apples.Id);
        TransactionItemResponse bread = stored.Items
            .Single(i => i.ItemId == ledger.Bread.Id);
        List<TransactionResponse> byItem = await TestApi.GetAsync<List<TransactionResponse>>(
            user.Client,
            Routes.TransactionsOfItem(ledger.Apples.Id)
        );
        using (Assert.EnterMultipleScope())
        {
            Assert.That(stored.OccurredAt, Is.EqualTo(request.OccurredAt));
            Assert.That(stored.CategoryId, Is.EqualTo(ledger.Category.Id));
            Assert.That(stored.FromAccountId, Is.EqualTo(ledger.Account.Id));
            Assert.That(stored.ToAccountId, Is.Null);
            Assert.That(stored.Items, Has.Count.EqualTo(2));

            Assert.That(apples.TotalPrice, Is.EqualTo(899.99m));
            Assert.That(apples.AmountValue, Is.EqualTo(1.255m));
            Assert.That(apples.AmountUnit, Is.EqualTo(EUnit.Kilogram));
            Assert.That(bread.TotalPrice, Is.EqualTo(1200m));
            Assert.That(bread.AmountValue, Is.EqualTo(2m));
            Assert.That(bread.AmountUnit, Is.EqualTo(EUnit.Piece));

            Assert.That(
                byItem.Select(t => t.Id),
                Is.EquivalentTo([stored.Id])
            );
        }
    }

    [Test]
    public async Task AUnitThatDoesNotMatchTheKindOfTheItemIsRejected()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        Ledger ledger = await CreateLedgerAsync(user);

        using HttpResponseMessage response = await user.Client.PostAsJsonAsync(
            Routes.Transactions,
            TestApi.Transaction(
                ledger.Category.Id,
                ledger.Account.Id,
                null,
                TestApi.Line(ledger.Apples.Id, 500m, 1m, EUnit.Liter)
            )
        );

        await HttpAssert.HasValidationErrorAsync(
            response,
            nameof(CreateTransactionItemRequest.Unit),
            Messages.Service("TransactionItemUnitCategoryMismatch")
        );
        Assert.That(await GetTransactionsOfAccountAsync(user, ledger.Account.Id), Is.Empty);
    }

    [Test]
    public async Task ATransactionWithoutAnAccountOrInTheFutureIsRejected()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        Ledger ledger = await CreateLedgerAsync(user);
        CreateTransactionRequest withoutAccount = TestApi.Transaction(
            ledger.Category.Id,
            null,
            null,
            TestApi.Line(ledger.Bread.Id, 100m)
        );
        CreateTransactionRequest inTheFuture = TestApi.Transaction(
            ledger.Category.Id,
            ledger.Account.Id,
            null,
            TestApi.Line(ledger.Bread.Id, 100m)
        );
        inTheFuture.OccurredAt = DateTime.UtcNow.AddDays(1);

        using HttpResponseMessage withoutAccountResponse = await user.Client.PostAsJsonAsync(
            Routes.Transactions,
            withoutAccount
        );
        using HttpResponseMessage inTheFutureResponse = await user.Client.PostAsJsonAsync(
            Routes.Transactions,
            inTheFuture
        );

        await HttpAssert.HasErrorMessageAsync(
            withoutAccountResponse,
            Messages.Request("TransactionEitherAccountRequired")
        );
        await HttpAssert.HasValidationErrorAsync(
            inTheFutureResponse,
            nameof(CreateTransactionRequest.OccurredAt),
            Messages.Request("TransactionOccurredAtFuture")
        );
    }

    [Test]
    public async Task ATransactionCannotUseTheAccountCategoryOrItemOfAnotherUser()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        using TestUser otherUser = await TestApi.CreateUserAsync();
        Ledger own = await CreateLedgerAsync(user);
        Ledger others = await CreateLedgerAsync(otherUser);

        using HttpResponseMessage foreignAccount = await user.Client.PostAsJsonAsync(
            Routes.Transactions,
            TestApi.Transaction(
                own.Category.Id,
                others.Account.Id,
                null,
                TestApi.Line(own.Bread.Id, 1m)
            )
        );
        using HttpResponseMessage foreignCategory = await user.Client.PostAsJsonAsync(
            Routes.Transactions,
            TestApi.Transaction(
                others.Category.Id,
                own.Account.Id,
                null,
                TestApi.Line(own.Bread.Id, 1m)
            )
        );
        using HttpResponseMessage foreignItem = await user.Client.PostAsJsonAsync(
            Routes.Transactions,
            TestApi.Transaction(
                own.Category.Id,
                own.Account.Id,
                null,
                TestApi.Line(others.Bread.Id, 1m)
            )
        );

        using (Assert.EnterMultipleScope())
        {
            Assert.That(foreignAccount.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(foreignCategory.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(foreignItem.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(await GetTransactionsOfAccountAsync(user, own.Account.Id), Is.Empty);
            Assert.That(await GetTransactionsOfAccountAsync(otherUser, others.Account.Id), Is.Empty);
        }
    }

    [Test]
    public async Task ATransactionIsInvisibleAndUntouchableForOtherUsers()
    {
        using TestUser owner = await TestApi.CreateUserAsync();
        using TestUser otherUser = await TestApi.CreateUserAsync();
        Ledger ledger = await CreateLedgerAsync(owner);
        TransactionResponse transaction = await TestApi.CreateTransactionAsync(owner, TestApi.Transaction(
            ledger.Category.Id,
            ledger.Account.Id,
            null,
            TestApi.Line(ledger.Apples.Id, 300m, 1m, EUnit.Kilogram),
            TestApi.Line(ledger.Bread.Id, 400m)
        ));

        List<TransactionResponse> seenByOther = await GetTransactionsOfAccountAsync(
            otherUser,
            ledger.Account.Id
        );
        using HttpResponseMessage deleteItem = await otherUser.Client.DeleteAsync(
            Routes.TransactionItem(transaction.Id, ledger.Bread.Id)
        );
        using HttpResponseMessage delete = await otherUser.Client.DeleteAsync(
            Routes.Transaction(transaction.Id)
        );

        using (Assert.EnterMultipleScope())
        {
            Assert.That(seenByOther, Is.Empty);
            Assert.That(deleteItem.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(
                (await GetTransactionsOfAccountAsync(owner, ledger.Account.Id)).Single().Items,
                Has.Count.EqualTo(2)
            );
        }
    }

    [Test]
    public async Task TheLastItemOfATransactionCannotBeDeleted()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        Ledger ledger = await CreateLedgerAsync(user);
        TransactionResponse transaction = await TestApi.CreateTransactionAsync(user, TestApi.Transaction(
            ledger.Category.Id,
            ledger.Account.Id,
            null,
            TestApi.Line(ledger.Apples.Id, 300m, 1m, EUnit.Kilogram),
            TestApi.Line(ledger.Bread.Id, 400m)
        ));

        await TestApi.ExpectAsync(
            user.Client.DeleteAsync(Routes.TransactionItem(transaction.Id, ledger.Apples.Id)),
            HttpStatusCode.NoContent
        );
        await TestApi.ExpectAsync(
            user.Client.DeleteAsync(Routes.TransactionItem(transaction.Id, ledger.Bread.Id)),
            HttpStatusCode.Conflict
        );

        TransactionResponse remaining = (await GetTransactionsOfAccountAsync(user, ledger.Account.Id)).Single();
        Assert.That(
            remaining.Items.Select(i => i.ItemId),
            Is.EquivalentTo([ledger.Bread.Id])
        );
    }

    [Test]
    public async Task DeletingATransactionDeletesItsItemsAndRestoresTheBalance()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        Ledger ledger = await CreateLedgerAsync(user);
        TransactionResponse transaction = await TestApi.CreateTransactionAsync(user, TestApi.Transaction(
            ledger.Category.Id,
            ledger.Account.Id,
            null,
            TestApi.Line(ledger.Apples.Id, 300m, 1m, EUnit.Kilogram),
            TestApi.Line(ledger.Bread.Id, 400m)
        ));

        await TestApi.ExpectAsync(
            user.Client.DeleteAsync(Routes.Transaction(transaction.Id)),
            HttpStatusCode.NoContent
        );

        int remainingItems = await TestDatabase.QueryAsync(context =>
            context.TransactionItems.CountAsync(ti => ti.TransactionId == transaction.Id)
        );
        List<AccountResponse> accounts = await TestApi.GetAsync<List<AccountResponse>>(
            user.Client,
            Routes.Accounts
        );
        using (Assert.EnterMultipleScope())
        {
            Assert.That(await GetTransactionsOfAccountAsync(user, ledger.Account.Id), Is.Empty);
            Assert.That(
                remainingItems,
                Is.Zero,
                "The items of the transaction should be deleted with it."
            );
            Assert.That(accounts.Single().CalculatedBalance, Is.EqualTo(10_000m));
        }
    }

    [Test]
    public async Task ListingTransactionsNeedsExactlyOneFilter()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        Ledger ledger = await CreateLedgerAsync(user);
        Uri bothFilters = new(
            $"api/transactions?accountId={ledger.Account.Id}&itemId={ledger.Bread.Id}",
            UriKind.Relative
        );

        using HttpResponseMessage withoutFilter = await user.Client.GetAsync(Routes.Transactions);
        using HttpResponseMessage withBothFilters = await user.Client.GetAsync(bothFilters);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(withoutFilter.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(withBothFilters.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }
    }
}
