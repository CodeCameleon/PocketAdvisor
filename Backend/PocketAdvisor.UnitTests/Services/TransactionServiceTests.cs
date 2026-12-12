using FluentResults;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using PocketAdvisor.Entities;
using PocketAdvisor.Entities.ValueObjects;
using PocketAdvisor.Enums;
using PocketAdvisor.Requests.Transactions;
using PocketAdvisor.Responses.Transactions;
using PocketAdvisor.Services.Implementations;
using PocketAdvisor.UnitTests.Fakes;
using PocketAdvisor.UnitTests.Helpers;

namespace PocketAdvisor.UnitTests.Services;

[TestFixture]
public sealed class TransactionServiceTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    private static readonly Guid OtherUserId = Guid.NewGuid();

    private FakeAccountRepository _accounts = null!;

    private FakeCategoryRepository _categories = null!;

    private FakeItemRepository _items = null!;

    private FakeTransactionItemRepository _transactionItems = null!;

    private FakeTransactionRepository _transactions = null!;

    private FakeTransactionManager _transactionManager = null!;

    private TransactionService _service = null!;

    private Account _wallet = null!;

    private Account _savings = null!;

    private Account _foreignAccount = null!;

    private Category _globalCategory = null!;

    private Category _personalCategory = null!;

    private Category _foreignCategory = null!;

    private Item _milk = null!;

    private Item _apple = null!;

    private Item _foreignItem = null!;

    [SetUp]
    public void SetUp()
    {
        _accounts = new();
        _categories = new();
        _items = new();
        _transactionItems = new();
        _transactions = new();
        _transactionManager = new();
        _service = new(
            NullLogger<TransactionService>.Instance,
            _transactionManager,
            _accounts,
            _categories,
            _items,
            _transactionItems,
            _transactions,
            new CreateTransactionRequestValidator()
        );

        _wallet = NewAccount("Wallet", UserId);
        _savings = NewAccount("Savings", UserId);
        _foreignAccount = NewAccount("Foreign", OtherUserId);
        _accounts.Seed(_wallet, _savings, _foreignAccount);

        _globalCategory = NewCategory("Groceries", null);
        _personalCategory = NewCategory("Hobbies", UserId);
        _foreignCategory = NewCategory("Secret", OtherUserId);
        _categories.Seed(_globalCategory, _personalCategory, _foreignCategory);

        _milk = NewItem("Milk", UserId, EUnitCategory.Volume);
        _apple = NewItem("Apple", UserId, EUnitCategory.Uncategorized);
        _foreignItem = NewItem("Bread", OtherUserId, EUnitCategory.Mass);
        _items.Seed(_milk, _apple, _foreignItem);
    }

    [TearDown]
    public async Task TearDown()
    {
        await _transactionManager.DisposeAsync();
    }

    /// <summary>
    /// Creates a new account with the specified name and owner.
    /// </summary>
    /// <param name="name">The name of the account.</param>
    /// <param name="userId">The ID of the user who owns the account.</param>
    /// <param name="currencyCode">The currency of the account.</param>
    /// <returns>The new account.</returns>
    private static Account NewAccount(string name, Guid userId, ECurrencyCode currencyCode = ECurrencyCode.Huf)
    {
        return new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            Balance = 0m,
            CurrencyCode = currencyCode,
            UserId = userId
        };
    }

    /// <summary>
    /// Creates and stores a new euro account of the user.
    /// </summary>
    /// <returns>The new account.</returns>
    private Account SeedEuroAccount()
    {
        Account account = NewAccount("Euro", UserId, ECurrencyCode.Eur);
        _accounts.Seed(account);

        return account;
    }

    /// <summary>
    /// Creates a transaction of one item between the specified accounts with the specified exchange rate.
    /// </summary>
    /// <param name="from">The account the money leaves, or <see langword="null" /> for an income.</param>
    /// <param name="to">The account the money arrives at, or <see langword="null" /> for an expense.</param>
    /// <param name="exchangeRate">The exchange rate given by the user.</param>
    /// <returns>The result of the operation.</returns>
    private Task<Result> CreateWithRateAsync(Account? from, Account? to, decimal? exchangeRate)
    {
        return _service.CreateTransactionAsync(new()
        {
            OccurredAt = DateTime.UtcNow.AddHours(-2),
            CategoryId = _globalCategory.Id,
            FromAccountId = from?.Id,
            ToAccountId = to?.Id,
            ExchangeRate = exchangeRate,
            Items = [ItemRequest(_apple, 4000m, 1m, EUnit.Piece)]
        }, UserId);
    }

    /// <summary>
    /// Creates a new category with the specified name and owner.
    /// </summary>
    /// <param name="name">The name of the category.</param>
    /// <param name="userId">
    /// The ID of the user who owns the category, or
    /// <see langword="null" /> for a global category.
    /// </param>
    /// <returns>The new category.</returns>
    private static Category NewCategory(string name, Guid? userId)
    {
        return new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            UserId = userId
        };
    }

    /// <summary>
    /// Creates a new item with the specified name, owner and unit category.
    /// </summary>
    /// <param name="name">The name of the item.</param>
    /// <param name="userId">The ID of the user who owns the item.</param>
    /// <param name="unitCategory">The unit category the item is measured in.</param>
    /// <returns>The new item.</returns>
    private static Item NewItem(string name, Guid userId, EUnitCategory unitCategory)
    {
        return new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            UnitCategory = unitCategory,
            UserId = userId
        };
    }

    /// <summary>
    /// Creates the request of one item of a transaction.
    /// </summary>
    /// <param name="item">The item that was bought or sold.</param>
    /// <param name="totalPrice">The total price paid for the amount.</param>
    /// <param name="amount">The amount of the item.</param>
    /// <param name="unit">The unit of the amount.</param>
    /// <returns>The new item request.</returns>
    private static CreateTransactionItemRequest ItemRequest(Item item, decimal totalPrice,
        decimal amount, EUnit unit)
    {
        return new()
        {
            ItemId = item.Id,
            TotalPrice = totalPrice,
            Amount = amount,
            Unit = unit
        };
    }

    /// <summary>
    /// Stores a transaction with its items, linked the
    /// way the database would load them.
    /// </summary>
    /// <param name="from">
    /// The account the money leaves, or
    /// <see langword="null" /> for an income.
    /// </param>
    /// <param name="to">
    /// The account the money arrives at, or
    /// <see langword="null" /> for an expense.
    /// </param>
    /// <param name="items">The items of the transaction.</param>
    /// <returns>The stored transaction.</returns>
    private Transaction SeedTransaction(Account? from, Account? to, params Item[] items)
    {
        Transaction transaction = new()
        {
            Id = Guid.NewGuid(),
            OccurredAt = DateTime.UtcNow.AddDays(-1),
            CategoryId = _globalCategory.Id,
            FromAccountId = from?.Id,
            ToAccountId = to?.Id,
            FromAccount = from,
            ToAccount = to
        };
        transaction.TransactionItems = items.Select(item => new TransactionItem
        {
            TransactionId = transaction.Id,
            ItemId = item.Id,
            TotalPrice = 100m,
            Amount = new Quantity(2m, EUnit.Piece),
            Transaction = transaction,
            Item = item
        }).ToList();

        _transactions.Seed(transaction);
        _transactionItems.Seed([.. transaction.TransactionItems]);

        return transaction;
    }

    [Test]
    public async Task CreatingAnExpenseStoresTheTransactionAndItsItems()
    {
        DateTime occurredAt = DateTime.UtcNow.AddHours(-2);

        Result result = await _service.CreateTransactionAsync(new()
        {
            OccurredAt = occurredAt,
            CategoryId = _globalCategory.Id,
            FromAccountId = _wallet.Id,
            ToAccountId = null,
            Items =
            [
                ItemRequest(_milk, 399m, 1.5m, EUnit.Liter),
                ItemRequest(_apple, 250m, 3m, EUnit.Piece)
            ]
        }, UserId);

        ResultAssert.IsSuccess(result);
        Transaction transaction = _transactions.Created.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(transaction.OccurredAt, Is.EqualTo(occurredAt));
            Assert.That(transaction.CategoryId, Is.EqualTo(_globalCategory.Id));
            Assert.That(transaction.FromAccountId, Is.EqualTo(_wallet.Id));
            Assert.That(transaction.ToAccountId, Is.Null);
            Assert.That(_transactionItems.Created, Has.Count.EqualTo(2));
            Assert.That(
                _transactionItems.Created.Select(ti => ti.TransactionId),
                Is.All.EqualTo(transaction.Id)
            );
            Assert.That(_transactionManager.IsSaved, Is.True);
            Assert.That(_transactionManager.IsCommitted, Is.True);
        }

        TransactionItem milk = _transactionItems.Created.Single(ti => ti.ItemId == _milk.Id);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(milk.TotalPrice, Is.EqualTo(399m));
            Assert.That(milk.Amount.Value, Is.EqualTo(1.5m));
            Assert.That(milk.Amount.Unit, Is.EqualTo(EUnit.Liter));
        }
    }

    [Test]
    public async Task ATransferBetweenOwnAccountsWithAPersonalCategoryIsAccepted()
    {
        Result result = await _service.CreateTransactionAsync(new()
        {
            OccurredAt = DateTime.UtcNow.AddHours(-2),
            CategoryId = _personalCategory.Id,
            FromAccountId = _wallet.Id,
            ToAccountId = _savings.Id,
            Items = [ItemRequest(_milk, 399m, 1m, EUnit.Liter)]
        }, UserId);

        ResultAssert.IsSuccess(result);
        Transaction transaction = _transactions.Created.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(transaction.ToAccountId, Is.EqualTo(_savings.Id));
            Assert.That(transaction.ExchangeRate, Is.Null);
        }
    }

    [Test]
    public async Task ATransferToAnotherCurrencyStoresTheRateGivenByTheUser()
    {
        Account euro = SeedEuroAccount();

        Result result = await CreateWithRateAsync(_wallet, euro, 0.00251m);

        ResultAssert.IsSuccess(result);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_transactions.Created.Single().ExchangeRate, Is.EqualTo(0.00251m));
            Assert.That(_transactionItems.Created.Single().TotalPrice, Is.EqualTo(4000m));
            Assert.That(_transactionManager.IsCommitted, Is.True);
        }
    }

    [Test]
    public async Task ATransferToAnotherCurrencyNeedsAnExchangeRate()
    {
        Account euro = SeedEuroAccount();

        Result result = await CreateWithRateAsync(_wallet, euro, null);

        ResultAssert.HasError(
            result,
            nameof(CreateTransactionRequest.ExchangeRate),
            Messages.Service("TransactionExchangeRateRequired")
        );

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_transactions.Created, Is.Empty);
            Assert.That(_transactionManager.IsBegun, Is.False);
        }
    }

    [Test]
    public async Task ATransferInTheSameCurrencyCannotHaveAnExchangeRate()
    {
        Result result = await CreateWithRateAsync(_wallet, _savings, 1.5m);

        ResultAssert.HasError(
            result,
            nameof(CreateTransactionRequest.ExchangeRate),
            Messages.Service("TransactionExchangeRateNotApplicable")
        );
        Assert.That(_transactions.Created, Is.Empty);
    }

    [Test]
    public async Task AnExpenseOrAnIncomeCannotHaveAnExchangeRate()
    {
        Account euro = SeedEuroAccount();

        Result expense = await CreateWithRateAsync(euro, null, 400m);
        Result income = await CreateWithRateAsync(null, euro, 400m);

        using (Assert.EnterMultipleScope())
        {
            ResultAssert.HasError(
                expense,
                nameof(CreateTransactionRequest.ExchangeRate),
                Messages.Service("TransactionExchangeRateNotApplicable")
            );
            ResultAssert.HasError(
                income,
                nameof(CreateTransactionRequest.ExchangeRate),
                Messages.Service("TransactionExchangeRateNotApplicable")
            );
            Assert.That(_transactions.Created, Is.Empty);
        }
    }

    [Test]
    public async Task AnExpenseFromAForeignCurrencyAccountNeedsNoRate()
    {
        Account euro = SeedEuroAccount();

        Result result = await CreateWithRateAsync(euro, null, null);

        ResultAssert.IsSuccess(result);
        Assert.That(_transactions.Created.Single().ExchangeRate, Is.Null);
    }

    [Test]
    public async Task AnAmountInAnyUnitOfTheItemsCategoryIsAccepted()
    {
        Result result = await _service.CreateTransactionAsync(new()
        {
            OccurredAt = DateTime.UtcNow.AddHours(-2),
            CategoryId = _globalCategory.Id,
            FromAccountId = _wallet.Id,
            Items = [ItemRequest(_milk, 120m, 250m, EUnit.Milliliter)]
        }, UserId);

        ResultAssert.IsSuccess(result);
    }

    [Test]
    public async Task AnInvalidRequestIsRejectedWithoutTouchingTheDatabase()
    {
        Result result = await _service.CreateTransactionAsync(new()
        {
            OccurredAt = DateTime.UtcNow.AddHours(-2),
            CategoryId = _globalCategory.Id,
            FromAccountId = _wallet.Id,
            Items = []
        }, UserId);

        ResultAssert.HasError(
            result,
            nameof(CreateTransactionRequest.Items),
            Messages.Request("TransactionItemsRequired")
        );

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_transactions.Created, Is.Empty);
            Assert.That(_transactionManager.IsBegun, Is.False);
        }
    }

    [Test]
    public async Task ThePersonalCategoryOfAnotherUserCannotBeUsed()
    {
        Result result = await _service.CreateTransactionAsync(new()
        {
            OccurredAt = DateTime.UtcNow.AddHours(-2),
            CategoryId = _foreignCategory.Id,
            FromAccountId = _wallet.Id,
            Items = [ItemRequest(_milk, 399m, 1m, EUnit.Liter)]
        }, UserId);

        ResultAssert.IsNotFound(result);
        Assert.That(_transactions.Created, Is.Empty);
    }

    [Test]
    public async Task MoneyCannotBeTakenFromTheAccountOfAnotherUser()
    {
        Result result = await _service.CreateTransactionAsync(new()
        {
            OccurredAt = DateTime.UtcNow.AddHours(-2),
            CategoryId = _globalCategory.Id,
            FromAccountId = _foreignAccount.Id,
            Items = [ItemRequest(_milk, 399m, 1m, EUnit.Liter)]
        }, UserId);

        ResultAssert.IsNotFound(result);
        Assert.That(_transactions.Created, Is.Empty);
    }

    [Test]
    public async Task MoneyCannotBeSentToTheAccountOfAnotherUser()
    {
        Result result = await _service.CreateTransactionAsync(new()
        {
            OccurredAt = DateTime.UtcNow.AddHours(-2),
            CategoryId = _globalCategory.Id,
            FromAccountId = _wallet.Id,
            ToAccountId = _foreignAccount.Id,
            Items = [ItemRequest(_milk, 399m, 1m, EUnit.Liter)]
        }, UserId);

        ResultAssert.IsNotFound(result);
        Assert.That(_transactions.Created, Is.Empty);
    }

    [Test]
    public async Task TheItemOfAnotherUserCannotBeUsed()
    {
        Result result = await _service.CreateTransactionAsync(new()
        {
            OccurredAt = DateTime.UtcNow.AddHours(-2),
            CategoryId = _globalCategory.Id,
            FromAccountId = _wallet.Id,
            Items = [ItemRequest(_foreignItem, 100m, 1m, EUnit.Kilogram)]
        }, UserId);

        ResultAssert.IsNotFound(result);
        Assert.That(_transactions.Created, Is.Empty);
    }

    [Test]
    public async Task AnUnknownItemCannotBeUsed()
    {
        Result result = await _service.CreateTransactionAsync(new()
        {
            OccurredAt = DateTime.UtcNow.AddHours(-2),
            CategoryId = _globalCategory.Id,
            FromAccountId = _wallet.Id,
            Items =
            [
                new()
                {
                    ItemId = Guid.NewGuid(),
                    TotalPrice = 100m,
                    Amount = 1m,
                    Unit = EUnit.Liter
                }
            ]
        }, UserId);

        ResultAssert.IsNotFound(result);
    }

    [TestCase(EUnit.Kilogram)]
    [TestCase(EUnit.Piece)]
    public async Task TheUnitMustBelongToTheUnitCategoryOfTheItem(EUnit unit)
    {
        Result result = await _service.CreateTransactionAsync(new()
        {
            OccurredAt = DateTime.UtcNow.AddHours(-2),
            CategoryId = _globalCategory.Id,
            FromAccountId = _wallet.Id,
            Items = [ItemRequest(_milk, 100m, 1m, unit)]
        }, UserId);

        ResultAssert.HasError(
            result,
            nameof(CreateTransactionItemRequest.Unit),
            Messages.Service("TransactionItemUnitCategoryMismatch")
        );

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_transactions.Created, Is.Empty);
            Assert.That(_transactionManager.IsBegun, Is.False);
        }
    }

    [Test]
    public async Task AnOwnExpenseCanBeDeleted()
    {
        Transaction transaction = SeedTransaction(_wallet, null, _milk);

        Result result = await _service.DeleteTransactionAsync(transaction.Id, UserId);

        ResultAssert.IsSuccess(result);
        Assert.That(_transactions.Deleted, Is.EqualTo([transaction]));
    }

    [Test]
    public async Task AnOwnIncomeCanBeDeleted()
    {
        Transaction transaction = SeedTransaction(null, _wallet, _milk);

        Result result = await _service.DeleteTransactionAsync(transaction.Id, UserId);

        ResultAssert.IsSuccess(result);
        Assert.That(_transactions.Deleted, Is.EqualTo([transaction]));
    }

    [Test]
    public async Task TheTransactionOfAnotherUserCannotBeDeleted()
    {
        Transaction transaction = SeedTransaction(_foreignAccount, null, _foreignItem);

        Result result = await _service.DeleteTransactionAsync(transaction.Id, UserId);

        ResultAssert.IsNotFound(result);
        Assert.That(_transactions.Deleted, Is.Empty);
    }

    [Test]
    public async Task AnItemCanBeRemovedFromATransactionThatHasOtherItems()
    {
        Transaction transaction = SeedTransaction(_wallet, null, _milk, _apple);
        TransactionItem milk = transaction.TransactionItems!.Single(ti => ti.ItemId == _milk.Id);

        Result result = await _service.DeleteTransactionItemAsync(transaction.Id, _milk.Id, UserId);

        ResultAssert.IsSuccess(result);
        Assert.That(_transactionItems.Deleted, Is.EqualTo([milk]));
    }

    [Test]
    public async Task TheLastItemOfATransactionCannotBeRemoved()
    {
        Transaction transaction = SeedTransaction(_wallet, null, _milk);

        Result result = await _service.DeleteTransactionItemAsync(transaction.Id, _milk.Id, UserId);

        ResultAssert.IsConflict(result);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_transactionItems.Deleted, Is.Empty);
            Assert.That(_transactionManager.IsBegun, Is.False);
        }
    }

    [Test]
    public async Task RemovingAnItemThatIsNotInTheTransactionReportsNotFound()
    {
        Transaction transaction = SeedTransaction(_wallet, null, _milk, _apple);

        Result result = await _service.DeleteTransactionItemAsync(transaction.Id, Guid.NewGuid(), UserId);

        ResultAssert.IsNotFound(result);
        Assert.That(_transactionItems.Deleted, Is.Empty);
    }

    [Test]
    public async Task AnItemCannotBeRemovedFromTheTransactionOfAnotherUser()
    {
        Transaction transaction = SeedTransaction(_foreignAccount, null, _foreignItem, _milk);

        Result result = await _service.DeleteTransactionItemAsync(transaction.Id, _foreignItem.Id, UserId);

        ResultAssert.IsNotFound(result);
        Assert.That(_transactionItems.Deleted, Is.Empty);
    }

    [Test]
    public async Task TheAccountHistoryContainsIncomingAndOutgoingTransactions()
    {
        Transaction outgoing = SeedTransaction(_wallet, null, _milk);
        Transaction incoming = SeedTransaction(null, _wallet, _apple);
        Transaction transfer = SeedTransaction(_savings, _wallet, _milk);
        SeedTransaction(_savings, null, _apple);

        IReadOnlyList<TransactionResponse> transactions = await _service.GetTransactionsAsync(_wallet.Id, UserId);

        Assert.That(
            transactions.Select(t => t.Id),
            Is.EquivalentTo([outgoing.Id, incoming.Id, transfer.Id])
        );
    }

    [Test]
    public async Task TheAccountHistoryIncludesTheItemsOfEachTransaction()
    {
        Transaction transaction = SeedTransaction(_wallet, null, _milk, _apple);

        IReadOnlyList<TransactionResponse> transactions = await _service.GetTransactionsAsync(_wallet.Id, UserId);

        TransactionResponse response = transactions.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(response.CategoryId, Is.EqualTo(transaction.CategoryId));
            Assert.That(response.FromAccountId, Is.EqualTo(_wallet.Id));
            Assert.That(response.ToAccountId, Is.Null);
            Assert.That(response.ExchangeRate, Is.Null);
            Assert.That(response.OccurredAt, Is.EqualTo(transaction.OccurredAt));
            Assert.That(
                response.Items.Select(i => i.ItemId),
                Is.EquivalentTo([_milk.Id, _apple.Id])
            );
            Assert.That(
                response.Items.Select(i => i.AmountValue),
                Is.All.EqualTo(2m)
            );
            Assert.That(
                response.Items.Select(i => i.AmountUnit),
                Is.All.EqualTo(EUnit.Piece)
            );
            Assert.That(
                response.Items.Select(i => i.TotalPrice),
                Is.All.EqualTo(100m)
            );
        }
    }

    [Test]
    public async Task TheAccountHistoryIncludesTheExchangeRateOfAConvertedTransfer()
    {
        Account euro = SeedEuroAccount();
        Transaction transfer = SeedTransaction(_wallet, euro, _apple);
        transfer.ExchangeRate = 0.0025m;

        IReadOnlyList<TransactionResponse> transactions = await _service.GetTransactionsAsync(euro.Id, UserId);

        Assert.That(transactions.Single().ExchangeRate, Is.EqualTo(0.0025m));
    }

    [Test]
    public async Task TheHistoryOfAnotherUsersAccountIsEmpty()
    {
        SeedTransaction(_foreignAccount, null, _foreignItem);

        IReadOnlyList<TransactionResponse> transactions =
            await _service.GetTransactionsAsync(_foreignAccount.Id, UserId);

        Assert.That(transactions, Is.Empty);
    }

    [Test]
    public async Task TheItemHistoryContainsTheOwnTransactionsWithThatItem()
    {
        Transaction withMilk = SeedTransaction(_wallet, null, _milk, _apple);
        Transaction incomeWithMilk = SeedTransaction(null, _savings, _milk);
        SeedTransaction(_wallet, null, _apple);
        SeedTransaction(_foreignAccount, null, _milk);

        IReadOnlyList<TransactionResponse> transactions =
            await _service.GetTransactionsByItemAsync(_milk.Id, UserId);

        Assert.That(
            transactions.Select(t => t.Id),
            Is.EquivalentTo([withMilk.Id, incomeWithMilk.Id])
        );
    }
}
