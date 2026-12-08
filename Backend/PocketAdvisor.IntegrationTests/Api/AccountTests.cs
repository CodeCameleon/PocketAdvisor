using System.Net;
using NUnit.Framework;
using PocketAdvisor.Enums;
using PocketAdvisor.IntegrationTests.Infrastructure;
using PocketAdvisor.Requests.Accounts;
using PocketAdvisor.Responses.Accounts;
using PocketAdvisor.Responses.Categories;
using PocketAdvisor.Responses.Items;

namespace PocketAdvisor.IntegrationTests.Api;

[TestFixture]
public sealed class AccountTests
{
    /// <summary>
    /// Lists the accounts of the user.
    /// </summary>
    /// <param name="user">The user whose accounts are listed.</param>
    /// <returns>The accounts of the user.</returns>
    private static Task<List<AccountResponse>> GetAccountsAsync(TestUser user)
    {
        return TestApi.GetAsync<List<AccountResponse>>(user.Client, Routes.Accounts);
    }

    [Test]
    public async Task ACreatedAccountIsListedWithATrimmedNameAndItsOpeningBalance()
    {
        using TestUser user = await TestApi.CreateUserAsync();

        await TestApi.ExpectAsync(
            user.Client.PostAsJsonAsync(Routes.Accounts, new CreateAccountRequest
            {
                Name = "  Bank  ",
                Balance = 1234.56m,
                CurrencyCode = ECurrencyCode.Eur
            }),
            HttpStatusCode.Created
        );

        List<AccountResponse> accounts = await GetAccountsAsync(user);

        Assert.That(accounts, Has.Count.EqualTo(1));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(accounts[0].Name, Is.EqualTo("Bank"));
            Assert.That(accounts[0].CalculatedBalance, Is.EqualTo(1234.56m));
            Assert.That(accounts[0].CurrencyCode, Is.EqualTo(ECurrencyCode.Eur));
        }
    }

    [Test]
    public async Task AnInvalidAccountIsRejected()
    {
        using TestUser user = await TestApi.CreateUserAsync();

        using HttpResponseMessage response = await user.Client
            .PostAsJsonAsync(Routes.Accounts, new CreateAccountRequest
            {
                Name = string.Empty,
                Balance = -1m,
                CurrencyCode = null
            });

        await HttpAssert.HasValidationErrorAsync(response, nameof(CreateAccountRequest.Name));
        await HttpAssert.HasValidationErrorAsync(response, nameof(CreateAccountRequest.Balance));
        await HttpAssert.HasValidationErrorAsync(response, nameof(CreateAccountRequest.CurrencyCode));
        Assert.That(await GetAccountsAsync(user), Is.Empty);
    }

    [Test]
    public async Task AccountNamesAreUniquePerUserOnly()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        using TestUser otherUser = await TestApi.CreateUserAsync();
        await TestApi.CreateAccountAsync(user, "Wallet");

        using HttpResponseMessage duplicate = await user.Client
            .PostAsJsonAsync(Routes.Accounts, new CreateAccountRequest
            {
                Name = "Wallet",
                Balance = 0m,
                CurrencyCode = ECurrencyCode.Huf
            });

        await HttpAssert.HasValidationErrorAsync(
            duplicate,
            nameof(CreateAccountRequest.Name),
            Messages.Service("AccountNameAlreadyExists")
        );
        AccountResponse otherUsersWallet = await TestApi.CreateAccountAsync(otherUser, "Wallet");
        Assert.That(otherUsersWallet.Name, Is.EqualTo("Wallet"));
    }

    [Test]
    public async Task AnAccountIsInvisibleAndUntouchableForOtherUsers()
    {
        using TestUser owner = await TestApi.CreateUserAsync();
        using TestUser otherUser = await TestApi.CreateUserAsync();
        AccountResponse account = await TestApi.CreateAccountAsync(owner, "Savings", 500m);

        List<AccountResponse> otherUsersAccounts = await GetAccountsAsync(otherUser);
        using HttpResponseMessage rename = await otherUser.Client.PatchAsJsonAsync(
            Routes.AccountName(account.Id),
            new UpdateAccountNameRequest
            {
                Name = "Taken over"
            }
        );
        using HttpResponseMessage delete = await otherUser.Client.DeleteAsync(
            Routes.Account(account.Id)
        );

        List<AccountResponse> ownersAccounts = await GetAccountsAsync(owner);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(otherUsersAccounts, Is.Empty);
            Assert.That(rename.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(ownersAccounts.Single().Name, Is.EqualTo("Savings"));
        }
    }

    [Test]
    public async Task RenamingAnAccountKeepsItsIdentityAndRejectsTheNameOfAnotherAccount()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        AccountResponse account = await TestApi.CreateAccountAsync(user, "Card", 100m);
        await TestApi.CreateAccountAsync(user, "Cash");

        await TestApi.ExpectAsync(
            user.Client.PatchAsJsonAsync(
                Routes.AccountName(account.Id),
                new UpdateAccountNameRequest
                {
                    Name = "Debit card"
                }
            ),
            HttpStatusCode.NoContent
        );
        using HttpResponseMessage clash = await user.Client.PatchAsJsonAsync(
            Routes.AccountName(account.Id),
            new UpdateAccountNameRequest
            {
                Name = "Cash"
            }
        );

        await HttpAssert.HasValidationErrorAsync(
            clash,
            nameof(UpdateAccountNameRequest.Name),
            Messages.Service("AccountNameAlreadyExists")
        );
        AccountResponse renamed = (await GetAccountsAsync(user)).Single(a =>
            a.Id == account.Id
        );
        using (Assert.EnterMultipleScope())
        {
            Assert.That(renamed.Name, Is.EqualTo("Debit card"));
            Assert.That(renamed.CalculatedBalance, Is.EqualTo(100m));
        }
    }

    [Test]
    public async Task TheCalculatedBalanceAddsIncomingAndSubtractsOutgoingTransactions()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        AccountResponse bank = await TestApi.CreateAccountAsync(user, "Bank", 1000m);
        AccountResponse wallet = await TestApi.CreateAccountAsync(user, "Wallet", 50m);
        CategoryResponse category = await TestApi.CreatePersonalCategoryAsync(user, "Living");
        ItemResponse groceries = await TestApi.CreateItemAsync(user, "Groceries");
        ItemResponse salary = await TestApi.CreateItemAsync(user, "Salary");
        ItemResponse cash = await TestApi.CreateItemAsync(user, "Cash withdrawal");

        // Expense of two lines from the bank, income to the bank, and a transfer from the bank to the wallet.
        await TestApi.CreateTransactionAsync(user, TestApi.Transaction(
            category.Id, bank.Id, null,
            TestApi.Line(groceries.Id, 100.25m), TestApi.Line(salary.Id, 49.75m)
        ));
        await TestApi.CreateTransactionAsync(user, TestApi.Transaction(
            category.Id, null, bank.Id,
            TestApi.Line(salary.Id, 500m)
        ));
        await TestApi.CreateTransactionAsync(user, TestApi.Transaction(
            category.Id, bank.Id, wallet.Id,
            TestApi.Line(cash.Id, 200m)
        ));

        List<AccountResponse> accounts = await GetAccountsAsync(user);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                accounts.Single(a => a.Id == bank.Id).CalculatedBalance,
                Is.EqualTo(1150m)
            );
            Assert.That(
                accounts.Single(a => a.Id == wallet.Id).CalculatedBalance,
                Is.EqualTo(250m)
            );
        }
    }

    [Test]
    public async Task AnAccountWithoutTransactionsCanBeDeleted()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        AccountResponse account = await TestApi.CreateAccountAsync(user, "Old account");

        await TestApi.ExpectAsync(
            user.Client.DeleteAsync(Routes.Account(account.Id)),
            HttpStatusCode.NoContent
        );

        Assert.That(await GetAccountsAsync(user), Is.Empty);
    }
}
