using FluentValidation.TestHelper;
using NUnit.Framework;
using PocketAdvisor.Requests.Categories;
using PocketAdvisor.UnitTests.Helpers;

namespace PocketAdvisor.UnitTests.Requests;

[TestFixture]
public sealed class CategoryRequestValidatorTests
{
    private readonly CreateCategoryRequestValidator _createValidator = new();

    private readonly UpdateCategoryNameRequestValidator _updateNameValidator = new();

    [TestCase("Groceries")]
    [TestCase("a")]
    public void AValidCreateRequestPasses(string name)
    {
        _createValidator.TestValidate(new CreateCategoryRequest
        {
            Name = name
        }).ShouldNotHaveAnyValidationErrors();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void TheNameIsRequiredOnCreate(string? name)
    {
        _createValidator.TestValidate(new CreateCategoryRequest
        {
            Name = name
        }).ShouldHaveValidationErrorFor(r =>
            r.Name
        ).WithErrorMessage(Messages.Request("CategoryNameRequired"));
    }

    [Test]
    public void TheNameMayHaveOneHundredCharactersOnCreate()
    {
        _createValidator.TestValidate(new CreateCategoryRequest
        {
            Name = new('a', 100)
        }).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void ANameLongerThanOneHundredCharactersIsRejectedOnCreate()
    {
        _createValidator.TestValidate(new CreateCategoryRequest
        {
            Name = new('a', 101)
        }).ShouldHaveValidationErrorFor(r =>
            r.Name
        ).WithErrorMessage(Messages.Request("CategoryNameTooLong"));
    }

    [Test]
    public void AValidUpdateNameRequestPasses()
    {
        _updateNameValidator.TestValidate(new UpdateCategoryNameRequest
        {
            Name = "Rent"
        }).ShouldNotHaveAnyValidationErrors();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void TheNameIsRequiredOnUpdate(string? name)
    {
        _updateNameValidator.TestValidate(new UpdateCategoryNameRequest
        {
            Name = name
        }).ShouldHaveValidationErrorFor(r =>
            r.Name
        ).WithErrorMessage(Messages.Request("CategoryNameRequired"));
    }

    [Test]
    public void TheNameMayHaveOneHundredCharactersOnUpdate()
    {
        _updateNameValidator.TestValidate(new UpdateCategoryNameRequest
        {
            Name = new('a', 100)
        }).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    public void ANameLongerThanOneHundredCharactersIsRejectedOnUpdate()
    {
        _updateNameValidator.TestValidate(new UpdateCategoryNameRequest
        {
            Name = new('a', 101)
        }).ShouldHaveValidationErrorFor(r =>
            r.Name
        ).WithErrorMessage(Messages.Request("CategoryNameTooLong"));
    }
}
