using FluentValidation.TestHelper;
using NUnit.Framework;
using PocketAdvisor.Enums;
using PocketAdvisor.Requests.Transactions;
using PocketAdvisor.UnitTests.Helpers;

namespace PocketAdvisor.UnitTests.Requests;

[TestFixture]
public sealed class TransactionRequestValidatorTests
{
    private readonly CreateTransactionRequestValidator _validator = new();

    private readonly CreateTransactionItemRequestValidator _itemValidator = new();

    /// <summary>
    /// A valid item for the transactions whose item list is not under test.
    /// </summary>
    private static CreateTransactionItemRequest ValidItem()
    {
        return new()
        {
            ItemId = Guid.NewGuid(),
            TotalPrice = 499.99m,
            Amount = 1.5m,
            Unit = EUnit.Kilogram
        };
    }

    /// <summary>
    /// Asserts an error of a rule that checks the whole request, which belongs to no single property.
    /// </summary>
    private static void AssertHasMessage<T>(TestValidationResult<T> result, string message)
    {
        Assert.That(result.Errors.Select(e => e.ErrorMessage), Does.Contain(message));
    }

    [Test]
    public void AnExpenseFromOneAccountPasses()
    {
        _validator.TestValidate(new CreateTransactionRequest
        {
            OccurredAt = DateTime.UtcNow.AddDays(-1),
            CategoryId = Guid.NewGuid(),
            FromAccountId = Guid.NewGuid(),
            ToAccountId = null,
            Items = [ValidItem()]
        }).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void AnIncomeToOneAccountPasses()
    {
        _validator.TestValidate(new CreateTransactionRequest
        {
            OccurredAt = DateTime.UtcNow.AddDays(-1),
            CategoryId = Guid.NewGuid(),
            FromAccountId = null,
            ToAccountId = Guid.NewGuid(),
            Items = [ValidItem()]
        }).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void ATransferBetweenTwoDifferentAccountsPasses()
    {
        _validator.TestValidate(new CreateTransactionRequest
        {
            OccurredAt = DateTime.UtcNow.AddDays(-1),
            CategoryId = Guid.NewGuid(),
            FromAccountId = Guid.NewGuid(),
            ToAccountId = Guid.NewGuid(),
            Items = [ValidItem()]
        }).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void ATransactionWithoutAnyAccountIsRejected()
    {
        AssertHasMessage(_validator.TestValidate(new CreateTransactionRequest
        {
            OccurredAt = DateTime.UtcNow.AddDays(-1),
            CategoryId = Guid.NewGuid(),
            FromAccountId = null,
            ToAccountId = null,
            Items = [ValidItem()]
        }), Messages.Request("TransactionEitherAccountRequired"));
    }

    [Test]
    public void ATransferToTheSameAccountIsRejected()
    {
        Guid accountId = Guid.NewGuid();

        AssertHasMessage(_validator.TestValidate(new CreateTransactionRequest
        {
            OccurredAt = DateTime.UtcNow.AddDays(-1),
            CategoryId = Guid.NewGuid(),
            FromAccountId = accountId,
            ToAccountId = accountId,
            Items = [ValidItem()]
        }), Messages.Request("TransactionAccountsSame"));
    }

    /// <summary>
    /// Creates a valid transfer request with the specified exchange rate.
    /// </summary>
    private static CreateTransactionRequest TransferWithRate(decimal? exchangeRate)
    {
        return new()
        {
            OccurredAt = DateTime.UtcNow.AddDays(-1),
            CategoryId = Guid.NewGuid(),
            FromAccountId = Guid.NewGuid(),
            ToAccountId = Guid.NewGuid(),
            ExchangeRate = exchangeRate,
            Items = [ValidItem()]
        };
    }

    [TestCase(null)]
    [TestCase(400)]
    [TestCase("0.0025")]
    public void AnExchangeRateThatFitsTheStoredPrecisionPasses(decimal? exchangeRate)
    {
        _validator.TestValidate(TransferWithRate(exchangeRate)).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void TheLargestExchangeRateOfTheStoredPrecisionPasses()
    {
        // A double test case argument cannot hold this value exactly, so it is a decimal literal here.
        _validator.TestValidate(TransferWithRate(99_999_999.9999999999m)).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void TrailingZerosDoNotCountAsDecimalPlacesOfTheExchangeRate()
    {
        _validator.TestValidate(TransferWithRate(0.002500000000000m)).ShouldNotHaveAnyValidationErrors();
    }

    [TestCase(0)]
    [TestCase("-1.5")]
    public void TheExchangeRateMustBePositive(decimal exchangeRate)
    {
        _validator.TestValidate(TransferWithRate(exchangeRate))
            .ShouldHaveValidationErrorFor(r => r.ExchangeRate)
            .WithErrorMessage(Messages.Request("TransactionExchangeRateNotPositive"));
    }

    [TestCase("0.00000000001")]
    [TestCase(100_000_000)]
    public void AnExchangeRateBeyondTheStoredPrecisionIsRejected(decimal exchangeRate)
    {
        _validator.TestValidate(TransferWithRate(exchangeRate))
            .ShouldHaveValidationErrorFor(r => r.ExchangeRate)
            .WithErrorMessage(Messages.Request("TransactionExchangeRatePrecision"));
    }

    [Test]
    public void TheOccurrenceTimeIsRequired()
    {
        _validator.TestValidate(new CreateTransactionRequest
        {
            OccurredAt = null,
            CategoryId = Guid.NewGuid(),
            FromAccountId = Guid.NewGuid(),
            Items = [ValidItem()]
        }).ShouldHaveValidationErrorFor(r =>
            r.OccurredAt
        ).WithErrorMessage(Messages.Request("TransactionOccurredAtRequired"));
    }

    [Test]
    public void ATransactionInTheFutureIsRejected()
    {
        _validator.TestValidate(new CreateTransactionRequest
        {
            OccurredAt = DateTime.UtcNow.AddHours(1),
            CategoryId = Guid.NewGuid(),
            FromAccountId = Guid.NewGuid(),
            Items = [ValidItem()]
        }).ShouldHaveValidationErrorFor(r =>
            r.OccurredAt
        ).WithErrorMessage(Messages.Request("TransactionOccurredAtFuture"));
    }

    [Test]
    public void TheCategoryIsRequired()
    {
        _validator.TestValidate(new CreateTransactionRequest
        {
            OccurredAt = DateTime.UtcNow.AddDays(-1),
            CategoryId = null,
            FromAccountId = Guid.NewGuid(),
            Items = [ValidItem()]
        }).ShouldHaveValidationErrorFor(r =>
            r.CategoryId
        ).WithErrorMessage(Messages.Request("TransactionCategoryIdRequired"));
    }

    [Test]
    public void TheItemListIsRequired()
    {
        _validator.TestValidate(new CreateTransactionRequest
        {
            OccurredAt = DateTime.UtcNow.AddDays(-1),
            CategoryId = Guid.NewGuid(),
            FromAccountId = Guid.NewGuid(),
            Items = null
        }).ShouldHaveValidationErrorFor(r =>
            r.Items
        ).WithErrorMessage(Messages.Request("TransactionItemsRequired"));
    }

    [Test]
    public void AnEmptyItemListIsRejected()
    {
        _validator.TestValidate(new CreateTransactionRequest
        {
            OccurredAt = DateTime.UtcNow.AddDays(-1),
            CategoryId = Guid.NewGuid(),
            FromAccountId = Guid.NewGuid(),
            Items = []
        }).ShouldHaveValidationErrorFor(r =>
            r.Items
        ).WithErrorMessage(Messages.Request("TransactionItemsRequired"));
    }

    [Test]
    public void EveryItemOfTheTransactionIsValidated()
    {
        _validator.TestValidate(new CreateTransactionRequest
        {
            OccurredAt = DateTime.UtcNow.AddDays(-1),
            CategoryId = Guid.NewGuid(),
            FromAccountId = Guid.NewGuid(),
            Items =
            [
                ValidItem(),
                new()
                {
                    ItemId = Guid.NewGuid(),
                    TotalPrice = -1m,
                    Amount = 1.5m,
                    Unit = EUnit.Kilogram
                }
            ]
        }).ShouldHaveValidationErrorFor(
            "Items[1].TotalPrice"
        ).WithErrorMessage(Messages.Request("TransactionItemTotalPriceNegative"));
    }

    [Test]
    public void AValidItemPasses()
    {
        _itemValidator.TestValidate(new CreateTransactionItemRequest
        {
            ItemId = Guid.NewGuid(),
            TotalPrice = 499.99m,
            Amount = 1.5m,
            Unit = EUnit.Kilogram
        }).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void TheItemIdIsRequired()
    {
        _itemValidator.TestValidate(new CreateTransactionItemRequest
        {
            ItemId = null,
            TotalPrice = 499.99m,
            Amount = 1.5m,
            Unit = EUnit.Kilogram
        }).ShouldHaveValidationErrorFor(r =>
            r.ItemId
        ).WithErrorMessage(Messages.Request("TransactionItemIdRequired"));
    }

    [Test]
    public void TheTotalPriceIsRequired()
    {
        _itemValidator.TestValidate(new CreateTransactionItemRequest
        {
            ItemId = Guid.NewGuid(),
            TotalPrice = null,
            Amount = 1.5m,
            Unit = EUnit.Kilogram
        }).ShouldHaveValidationErrorFor(r =>
            r.TotalPrice
        ).WithErrorMessage(Messages.Request("TransactionItemTotalPriceRequired"));
    }

    [Test]
    public void AFreeItemIsAccepted()
    {
        _itemValidator.TestValidate(new CreateTransactionItemRequest
        {
            ItemId = Guid.NewGuid(),
            TotalPrice = 0m,
            Amount = 1.5m,
            Unit = EUnit.Kilogram
        }).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void ANegativeTotalPriceIsRejected()
    {
        _itemValidator.TestValidate(new CreateTransactionItemRequest
        {
            ItemId = Guid.NewGuid(),
            TotalPrice = -0.01m,
            Amount = 1.5m,
            Unit = EUnit.Kilogram
        }).ShouldHaveValidationErrorFor(r =>
            r.TotalPrice
        ).WithErrorMessage(Messages.Request("TransactionItemTotalPriceNegative"));
    }

    [Test]
    public void TheAmountIsRequired()
    {
        _itemValidator.TestValidate(new CreateTransactionItemRequest
        {
            ItemId = Guid.NewGuid(),
            TotalPrice = 499.99m,
            Amount = null,
            Unit = EUnit.Kilogram
        }).ShouldHaveValidationErrorFor(r =>
            r.Amount
        ).WithErrorMessage(Messages.Request("TransactionItemAmountRequired"));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void TheAmountMustBePositive(decimal amount)
    {
        _itemValidator.TestValidate(new CreateTransactionItemRequest
        {
            ItemId = Guid.NewGuid(),
            TotalPrice = 499.99m,
            Amount = amount,
            Unit = EUnit.Kilogram
        }).ShouldHaveValidationErrorFor(r =>
            r.Amount
        ).WithErrorMessage(Messages.Request("TransactionItemAmountNegative"));
    }

    [Test]
    public void ASmallPositiveAmountIsAccepted()
    {
        _itemValidator.TestValidate(new CreateTransactionItemRequest
        {
            ItemId = Guid.NewGuid(),
            TotalPrice = 499.99m,
            Amount = 0.000001m,
            Unit = EUnit.Kilogram
        }).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void TheUnitIsRequired()
    {
        _itemValidator.TestValidate(new CreateTransactionItemRequest
        {
            ItemId = Guid.NewGuid(),
            TotalPrice = 499.99m,
            Amount = 1.5m,
            Unit = null
        }).ShouldHaveValidationErrorFor(r =>
            r.Unit
        ).WithErrorMessage(Messages.Request("TransactionItemUnitRequired"));
    }

    [Test]
    public void AnUndefinedUnitIsRejected()
    {
        _itemValidator.TestValidate(new CreateTransactionItemRequest
        {
            ItemId = Guid.NewGuid(),
            TotalPrice = 499.99m,
            Amount = 1.5m,
            Unit = (EUnit)999
        }).ShouldHaveValidationErrorFor(r =>
            r.Unit
        ).WithErrorMessage(Messages.Request("TransactionItemUnitInvalid"));
    }
}
