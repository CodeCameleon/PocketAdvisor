using FluentValidation.TestHelper;
using NUnit.Framework;
using PocketAdvisor.Enums;
using PocketAdvisor.Requests.Accounts;
using PocketAdvisor.UnitTests.Helpers;

namespace PocketAdvisor.UnitTests.Requests;

[TestFixture]
public sealed class AccountRequestValidatorTests
{
    private readonly CreateAccountRequestValidator _createValidator = new();

    private readonly UpdateAccountNameRequestValidator _updateNameValidator = new();

    [Test]
    public void AValidCreateRequestPasses()
    {
        _createValidator.TestValidate(new CreateAccountRequest
        {
            Name = "Wallet",
            Balance = 1000m,
            CurrencyCode = ECurrencyCode.Huf
        }).ShouldNotHaveAnyValidationErrors();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void TheNameIsRequiredOnCreate(string? name)
    {
        _createValidator.TestValidate(new CreateAccountRequest
        {
            Name = name,
            Balance = 1000m,
            CurrencyCode = ECurrencyCode.Huf
        }).ShouldHaveValidationErrorFor(r =>
            r.Name
        ).WithErrorMessage(Messages.Request("AccountNameRequired"));
    }

    [TestCase(1)]
    [TestCase(100)]
    public void ANameUpToOneHundredCharactersIsAcceptedOnCreate(int length)
    {
        _createValidator.TestValidate(new CreateAccountRequest
        {
            Name = new('a', length),
            Balance = 1000m,
            CurrencyCode = ECurrencyCode.Huf
        }).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void ANameLongerThanOneHundredCharactersIsRejectedOnCreate()
    {
        _createValidator.TestValidate(new CreateAccountRequest
        {
            Name = new('a', 101),
            Balance = 1000m,
            CurrencyCode = ECurrencyCode.Huf
        }).ShouldHaveValidationErrorFor(r =>
            r.Name
        ).WithErrorMessage(Messages.Request("AccountNameTooLong"));
    }

    [Test]
    public void TheBalanceIsRequired()
    {
        _createValidator.TestValidate(new CreateAccountRequest
        {
            Name = "Wallet",
            Balance = null,
            CurrencyCode = ECurrencyCode.Huf
        }).ShouldHaveValidationErrorFor(r =>
            r.Balance
        ).WithErrorMessage(Messages.Request("AccountBalanceRequired"));
    }

    [Test]
    public void AZeroBalanceIsAccepted()
    {
        _createValidator.TestValidate(new CreateAccountRequest
        {
            Name = "Wallet",
            Balance = 0m,
            CurrencyCode = ECurrencyCode.Huf
        }).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void ANegativeBalanceIsRejected()
    {
        _createValidator.TestValidate(new CreateAccountRequest
        {
            Name = "Wallet",
            Balance = -0.01m,
            CurrencyCode = ECurrencyCode.Huf
        }).ShouldHaveValidationErrorFor(r =>
            r.Balance
        ).WithErrorMessage(Messages.Request("AccountBalanceNegative"));
    }

    [Test]
    public void TheCurrencyCodeIsRequired()
    {
        _createValidator.TestValidate(new CreateAccountRequest
        {
            Name = "Wallet",
            Balance = 1000m,
            CurrencyCode = null
        }).ShouldHaveValidationErrorFor(r =>
            r.CurrencyCode
        ).WithErrorMessage(Messages.Request("AccountCurrencyCodeRequired"));
    }

    [Test]
    public void AnUndefinedCurrencyCodeIsRejected()
    {
        _createValidator.TestValidate(new CreateAccountRequest
        {
            Name = "Wallet",
            Balance = 1000m,
            CurrencyCode = (ECurrencyCode)(-1)
        }).ShouldHaveValidationErrorFor(r =>
            r.CurrencyCode
        ).WithErrorMessage(Messages.Request("AccountCurrencyCodeInvalid"));
    }

    [Test]
    public void AnEmptyCreateRequestReportsEveryMissingField()
    {
        TestValidationResult<CreateAccountRequest> result = _createValidator.TestValidate(new CreateAccountRequest());

        result.ShouldHaveValidationErrorFor(r => r.Name);
        result.ShouldHaveValidationErrorFor(r => r.Balance);
        result.ShouldHaveValidationErrorFor(r => r.CurrencyCode);
    }

    [Test]
    public void AValidUpdateNameRequestPasses()
    {
        _updateNameValidator.TestValidate(new UpdateAccountNameRequest
        {
            Name = "Savings"
        }).ShouldNotHaveAnyValidationErrors();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void TheNameIsRequiredOnUpdate(string? name)
    {
        _updateNameValidator.TestValidate(new UpdateAccountNameRequest
        {
            Name = name
        }).ShouldHaveValidationErrorFor(r =>
            r.Name
        ).WithErrorMessage(Messages.Request("AccountNameRequired"));
    }

    [Test]
    public void TheNameMayHaveOneHundredCharactersOnUpdate()
    {
        _updateNameValidator.TestValidate(new UpdateAccountNameRequest
        {
            Name = new('a', 100)
        }).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void ANameLongerThanOneHundredCharactersIsRejectedOnUpdate()
    {
        _updateNameValidator.TestValidate(new UpdateAccountNameRequest
        {
            Name = new('a', 101)
        }).ShouldHaveValidationErrorFor(r =>
            r.Name
        ).WithErrorMessage(Messages.Request("AccountNameTooLong"));
    }
}
