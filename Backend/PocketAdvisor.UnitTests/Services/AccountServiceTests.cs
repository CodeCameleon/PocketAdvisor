using FluentResults;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using PocketAdvisor.Entities;
using PocketAdvisor.Enums;
using PocketAdvisor.Requests.Accounts;
using PocketAdvisor.Responses.Accounts;
using PocketAdvisor.Services.Implementations;
using PocketAdvisor.UnitTests.Fakes;
using PocketAdvisor.UnitTests.Helpers;

namespace PocketAdvisor.UnitTests.Services;

[TestFixture]
public sealed class AccountServiceTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    private static readonly Guid OtherUserId = Guid.NewGuid();

    private FakeAccountRepository _accounts = null!;

    private FakeTransactionManager _transactionManager = null!;

    private AccountService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _accounts = new();
        _transactionManager = new();
        _service = new(
            NullLogger<AccountService>.Instance,
            _transactionManager,
            _accounts,
            new CreateAccountRequestValidator(),
            new UpdateAccountNameRequestValidator()
        );
    }

    [TearDown]
    public async Task TearDown()
    {
        await _transactionManager.DisposeAsync();
    }

    /// <summary>
    /// Creates a new account with the specified name, owner and opening balance.
    /// </summary>
    /// <param name="name">The name of the account.</param>
    /// <param name="userId">The ID of the user who owns the account.</param>
    /// <param name="balance">The opening balance of the account.</param>
    /// <returns>The new account.</returns>
    private static Account NewAccount(string name, Guid userId, decimal balance = 0m)
    {
        return new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            Balance = balance,
            CurrencyCode = ECurrencyCode.Huf,
            UserId = userId,
            IncomingTransactions = [],
            OutgoingTransactions = []
        };
    }

    /// <summary>
    /// Creates a new transaction with one item for each of the specified prices.
    /// </summary>
    /// <param name="prices">The total prices of the items of the transaction.</param>
    /// <returns>The new transaction.</returns>
    private static Transaction NewTransaction(params decimal[] prices)
    {
        Guid transactionId = Guid.NewGuid();

        return new()
        {
            Id = transactionId,
            OccurredAt = DateTime.UtcNow,
            CategoryId = Guid.NewGuid(),
            FromAccountId = null,
            ToAccountId = null,
            TransactionItems = prices.Select(price => new TransactionItem
            {
                TransactionId = transactionId,
                ItemId = Guid.NewGuid(),
                TotalPrice = price,
                Amount = new(1m, EUnit.Piece)
            }).ToList()
        };
    }

    [Test]
    public async Task CreatingAnAccountStoresItForTheUserInsideATransaction()
    {
        Result result = await _service.CreateAccountAsync(new()
        {
            Name = "  Wallet  ",
            Balance = 1500m,
            CurrencyCode = ECurrencyCode.Eur
        }, UserId);

        ResultAssert.IsSuccess(result);
        Assert.That(_accounts.Created, Has.Count.EqualTo(1));

        Account account = _accounts.Created[0];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                account.Name,
                Is.EqualTo("Wallet"),
                "The name is stored without the surrounding spaces."
            );
            Assert.That(account.Balance, Is.EqualTo(1500m));
            Assert.That(account.CurrencyCode, Is.EqualTo(ECurrencyCode.Eur));
            Assert.That(account.UserId, Is.EqualTo(UserId));
            Assert.That(_transactionManager.IsCommitted, Is.True);
        }
    }

    [Test]
    public async Task AnInvalidCreateRequestIsRejectedWithoutTouchingTheDatabase()
    {
        Result result = await _service.CreateAccountAsync(new()
        {
            Name = "",
            Balance = -1m,
            CurrencyCode = ECurrencyCode.Huf
        }, UserId);

        ResultAssert.HasError(
            result,
            nameof(CreateAccountRequest.Name),
            Messages.Request("AccountNameRequired")
        );
        ResultAssert.HasError(
            result,
            nameof(CreateAccountRequest.Balance),
            Messages.Request("AccountBalanceNegative")
        );

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_accounts.Created, Is.Empty);
            Assert.That(_transactionManager.IsBegun, Is.False);
        }
    }

    [Test]
    public async Task AUserCannotHaveTwoAccountsWithTheSameName()
    {
        _accounts.Seed(NewAccount("Wallet", UserId));

        Result result = await _service.CreateAccountAsync(new()
        {
            Name = " Wallet ",
            Balance = 0m,
            CurrencyCode = ECurrencyCode.Huf
        }, UserId);

        ResultAssert.HasError(
            result,
            nameof(CreateAccountRequest.Name),
            Messages.Service("AccountNameAlreadyExists")
        );

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_accounts.Created, Is.Empty);
            Assert.That(_transactionManager.IsBegun, Is.False);
        }
    }

    [Test]
    public async Task DifferentUsersMayUseTheSameAccountName()
    {
        _accounts.Seed(NewAccount("Wallet", OtherUserId));

        Result result = await _service.CreateAccountAsync(new()
        {
            Name = "Wallet",
            Balance = 0m,
            CurrencyCode = ECurrencyCode.Huf
        }, UserId);

        ResultAssert.IsSuccess(result);
        Assert.That(_accounts.Created, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task DeletingAnOwnAccountRemovesIt()
    {
        Account account = NewAccount("Wallet", UserId);
        _accounts.Seed(account);

        Result result = await _service.DeleteAccountAsync(account.Id, UserId);

        ResultAssert.IsSuccess(result);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_accounts.Deleted, Is.EqualTo([account]));
            Assert.That(_transactionManager.IsCommitted, Is.True);
        }
    }

    [Test]
    public async Task TheAccountOfAnotherUserCannotBeDeleted()
    {
        Account account = NewAccount("Wallet", OtherUserId);
        _accounts.Seed(account);

        Result result = await _service.DeleteAccountAsync(account.Id, UserId);

        ResultAssert.IsNotFound(result);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_accounts.Deleted, Is.Empty);
            Assert.That(_transactionManager.IsBegun, Is.False);
        }
    }

    [Test]
    public async Task DeletingAnUnknownAccountReportsNotFound()
    {
        Result result = await _service.DeleteAccountAsync(Guid.NewGuid(), UserId);

        ResultAssert.IsNotFound(result);
    }

    [Test]
    public async Task TheAccountListContainsOnlyTheAccountsOfTheUser()
    {
        Account own = NewAccount("Wallet", UserId);
        _accounts.Seed(own, NewAccount("Foreign", OtherUserId));

        IReadOnlyList<AccountResponse> accounts = await _service.GetAccountsAsync(UserId);

        Assert.That(accounts.Select(a => a.Id), Is.EqualTo([own.Id]));
    }

    [Test]
    public async Task TheCalculatedBalanceAddsIncomeAndSubtractsExpenses()
    {
        Account account = NewAccount("Wallet", UserId, balance: 1000m);
        account.IncomingTransactions = [NewTransaction(200m, 50m), NewTransaction(0.5m)];
        account.OutgoingTransactions = [NewTransaction(300m)];
        _accounts.Seed(account);

        IReadOnlyList<AccountResponse> accounts = await _service.GetAccountsAsync(UserId);

        Assert.That(accounts, Has.Count.EqualTo(1));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(accounts[0].CalculatedBalance, Is.EqualTo(950.5m));
            Assert.That(accounts[0].Name, Is.EqualTo("Wallet"));
            Assert.That(accounts[0].CurrencyCode, Is.EqualTo(ECurrencyCode.Huf));
        }
    }

    [Test]
    public async Task AnIncomingTransferFromAnotherCurrencyIsConvertedPerItem()
    {
        Account account = NewAccount("Euro savings", UserId, balance: 200m);
        Transaction incoming = NewTransaction(1000m, 7m);
        incoming.ExchangeRate = 0.0031m;
        Transaction outgoing = NewTransaction(100m);
        outgoing.ExchangeRate = 400m;
        account.IncomingTransactions = [incoming];
        account.OutgoingTransactions = [outgoing];
        _accounts.Seed(account);

        IReadOnlyList<AccountResponse> accounts = await _service.GetAccountsAsync(UserId);

        // 1000 * 0.0031 = 3.10 and 7 * 0.0031 = 0.0217, rounded to 0.02. The outgoing transfer is in the
        // currency of this account, so its rate (applied by the destination account) is ignored here.
        Assert.That(accounts.Single().CalculatedBalance, Is.EqualTo(200m + 3.10m + 0.02m - 100m));
    }

    [Test]
    public async Task TransactionsWithoutItemsDoNotChangeTheBalance()
    {
        Account account = NewAccount("Wallet", UserId, balance: 250m);
        Transaction transactionWithoutItems = new()
        {
            OccurredAt = DateTime.UtcNow,
            CategoryId = Guid.NewGuid(),
            FromAccountId = null,
            ToAccountId = account.Id,
            TransactionItems = []
        };
        account.IncomingTransactions = [transactionWithoutItems];
        _accounts.Seed(account);

        IReadOnlyList<AccountResponse> accounts = await _service.GetAccountsAsync(UserId);

        Assert.That(accounts.Single().CalculatedBalance, Is.EqualTo(250m));
    }

    [Test]
    public async Task AnAccountWithoutTransactionsKeepsItsOpeningBalance()
    {
        _accounts.Seed(NewAccount("Wallet", UserId, balance: 123.45m));

        IReadOnlyList<AccountResponse> accounts = await _service.GetAccountsAsync(UserId);

        Assert.That(accounts.Single().CalculatedBalance, Is.EqualTo(123.45m));
    }

    [Test]
    public async Task RenamingAnAccountStoresTheTrimmedName()
    {
        Account account = NewAccount("Wallet", UserId);
        _accounts.Seed(account);

        Result result = await _service.UpdateAccountNameAsync(account.Id, new()
        {
            Name = "  Savings "
        }, UserId);

        ResultAssert.IsSuccess(result);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(account.Name, Is.EqualTo("Savings"));
            Assert.That(_transactionManager.IsCommitted, Is.True);
        }
    }

    [Test]
    public async Task AnAccountCanKeepItsOwnName()
    {
        Account account = NewAccount("Wallet", UserId);
        _accounts.Seed(account);

        Result result = await _service.UpdateAccountNameAsync(account.Id, new()
        {
            Name = "Wallet"
        }, UserId);

        ResultAssert.IsSuccess(result);
    }

    [Test]
    public async Task AnAccountCannotBeRenamedToTheNameOfAnotherOwnAccount()
    {
        Account account = NewAccount("Wallet", UserId);
        _accounts.Seed(account, NewAccount("Savings", UserId));

        Result result = await _service.UpdateAccountNameAsync(account.Id, new()
        {
            Name = "Savings"
        }, UserId);

        ResultAssert.HasError(
            result,
            nameof(UpdateAccountNameRequest.Name),
            Messages.Service("AccountNameAlreadyExists")
        );

        using (Assert.EnterMultipleScope())
        {
            Assert.That(account.Name, Is.EqualTo("Wallet"));
            Assert.That(_transactionManager.IsBegun, Is.False);
        }
    }

    [Test]
    public async Task TheAccountOfAnotherUserCannotBeRenamed()
    {
        Account account = NewAccount("Wallet", OtherUserId);
        _accounts.Seed(account);

        Result result = await _service.UpdateAccountNameAsync(account.Id, new()
        {
            Name = "Mine now"
        }, UserId);

        ResultAssert.IsNotFound(result);
        Assert.That(account.Name, Is.EqualTo("Wallet"));
    }

    [Test]
    public async Task AnInvalidRenameRequestIsRejected()
    {
        Account account = NewAccount("Wallet", UserId);
        _accounts.Seed(account);

        Result result = await _service.UpdateAccountNameAsync(account.Id, new()
        {
            Name = new('a', 101)
        }, UserId);

        ResultAssert.HasError(
            result,
            nameof(UpdateAccountNameRequest.Name),
            Messages.Request("AccountNameTooLong")
        );
        Assert.That(account.Name, Is.EqualTo("Wallet"));
    }
}
