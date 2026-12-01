using FluentValidation.TestHelper;
using NUnit.Framework;
using PocketAdvisor.Enums;
using PocketAdvisor.Requests.Items;
using PocketAdvisor.UnitTests.Helpers;

namespace PocketAdvisor.UnitTests.Requests;

[TestFixture]
public sealed class ItemRequestValidatorTests
{
    private readonly CreateItemRequestValidator _createValidator = new();

    private readonly UpdateItemNameRequestValidator _updateNameValidator = new();

    [TestCase(EUnitCategory.Uncategorized)]
    [TestCase(EUnitCategory.Mass)]
    [TestCase(EUnitCategory.DataSize)]
    public void AValidCreateRequestPasses(EUnitCategory unitCategory)
    {
        _createValidator.TestValidate(new CreateItemRequest
        {
            Name = "Milk",
            UnitCategory = unitCategory
        }).ShouldNotHaveAnyValidationErrors();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void TheNameIsRequiredOnCreate(string? name)
    {
        _createValidator.TestValidate(new CreateItemRequest
        {
            Name = name,
            UnitCategory = EUnitCategory.Mass
        }).ShouldHaveValidationErrorFor(r =>
            r.Name
        ).WithErrorMessage(Messages.Request("ItemNameRequired"));
    }

    [Test]
    public void TheNameMayHaveOneHundredCharactersOnCreate()
    {
        _createValidator.TestValidate(new CreateItemRequest
        {
            Name = new('a', 100),
            UnitCategory = EUnitCategory.Mass
        }).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void ANameLongerThanOneHundredCharactersIsRejectedOnCreate()
    {
        _createValidator.TestValidate(new CreateItemRequest
        {
            Name = new('a', 101),
            UnitCategory = EUnitCategory.Mass
        }).ShouldHaveValidationErrorFor(r =>
            r.Name
        ).WithErrorMessage(Messages.Request("ItemNameTooLong"));
    }

    [Test]
    public void TheUnitCategoryIsRequired()
    {
        _createValidator.TestValidate(new CreateItemRequest
        {
            Name = "Milk",
            UnitCategory = null
        }).ShouldHaveValidationErrorFor(r =>
            r.UnitCategory
        ).WithErrorMessage(Messages.Request("ItemUnitCategoryRequired"));
    }

    [TestCase(0)]
    [TestCase(9)]
    public void AnUndefinedUnitCategoryIsRejected(int unitCategory)
    {
        _createValidator.TestValidate(new CreateItemRequest
        {
            Name = "Milk",
            UnitCategory = (EUnitCategory)unitCategory
        }).ShouldHaveValidationErrorFor(r =>
            r.UnitCategory
        ).WithErrorMessage(Messages.Request("ItemUnitCategoryInvalid"));
    }

    [Test]
    public void AValidUpdateNameRequestPasses()
    {
        _updateNameValidator.TestValidate(new UpdateItemNameRequest
        {
            Name = "Bread"
        }).ShouldNotHaveAnyValidationErrors();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void TheNameIsRequiredOnUpdate(string? name)
    {
        _updateNameValidator.TestValidate(new UpdateItemNameRequest
        {
            Name = name
        }).ShouldHaveValidationErrorFor(r =>
            r.Name
        ).WithErrorMessage(Messages.Request("ItemNameRequired"));
    }

    [Test]
    public void ANameLongerThanOneHundredCharactersIsRejectedOnUpdate()
    {
        _updateNameValidator.TestValidate(new UpdateItemNameRequest
        {
            Name = new('a', 101)
        }).ShouldHaveValidationErrorFor(r =>
            r.Name
        ).WithErrorMessage(Messages.Request("ItemNameTooLong"));
    }
}
