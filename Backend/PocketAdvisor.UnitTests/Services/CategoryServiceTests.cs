using FluentResults;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using PocketAdvisor.Entities;
using PocketAdvisor.Requests.Categories;
using PocketAdvisor.Responses.Categories;
using PocketAdvisor.Services.Implementations;
using PocketAdvisor.UnitTests.Fakes;
using PocketAdvisor.UnitTests.Helpers;

namespace PocketAdvisor.UnitTests.Services;

[TestFixture]
public sealed class CategoryServiceTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    private static readonly Guid OtherUserId = Guid.NewGuid();

    private FakeCategoryRepository _categories = null!;

    private FakeTransactionRepository _transactions = null!;

    private FakeTransactionManager _transactionManager = null!;

    private CategoryService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _categories = new();
        _transactions = new();
        _transactionManager = new();
        _service = new(
            NullLogger<CategoryService>.Instance,
            _transactionManager,
            _categories,
            _transactions,
            new CreateCategoryRequestValidator(),
            new UpdateCategoryNameRequestValidator()
        );
    }

    [TearDown]
    public async Task TearDown()
    {
        await _transactionManager.DisposeAsync();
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
    /// Creates a new transaction with the specified category.
    /// </summary>
    /// <param name="category">The category of the transaction.</param>
    /// <returns>The new transaction.</returns>
    private static Transaction NewTransaction(Category category)
    {
        return new()
        {
            Id = Guid.NewGuid(),
            OccurredAt = DateTime.UtcNow,
            CategoryId = category.Id,
            FromAccountId = Guid.NewGuid(),
            ToAccountId = null
        };
    }

    [Test]
    public async Task CreatingAPersonalCategoryStoresItForTheUser()
    {
        Result result = await _service.CreatePersonalCategoryAsync(new()
        {
            Name = " Hobbies "
        }, UserId);

        ResultAssert.IsSuccess(result);
        Assert.That(_categories.Created, Has.Count.EqualTo(1));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_categories.Created[0].Name, Is.EqualTo("Hobbies"));
            Assert.That(_categories.Created[0].UserId, Is.EqualTo(UserId));
            Assert.That(_transactionManager.IsCommitted, Is.True);
        }
    }

    [Test]
    public async Task APersonalCategoryCannotHaveTheNameOfAGlobalCategory()
    {
        _categories.Seed(NewCategory("Groceries", null));

        Result result = await _service.CreatePersonalCategoryAsync(new()
        {
            Name = "Groceries"
        }, UserId);

        ResultAssert.HasError(
            result,
            nameof(CreateCategoryRequest.Name),
            Messages.Service("CategoryNameAlreadyExists")
        );
        Assert.That(_categories.Created, Is.Empty);
    }

    [Test]
    public async Task AUserCannotHaveTwoPersonalCategoriesWithTheSameName()
    {
        _categories.Seed(NewCategory("Hobbies", UserId));

        Result result = await _service.CreatePersonalCategoryAsync(new()
        {
            Name = "Hobbies"
        }, UserId);

        ResultAssert.HasError(
            result,
            nameof(CreateCategoryRequest.Name),
            Messages.Service("CategoryNameAlreadyExists")
        );
    }

    [Test]
    public async Task ThePersonalCategoriesOfOtherUsersDoNotBlockAName()
    {
        _categories.Seed(NewCategory("Hobbies", OtherUserId));

        Result result = await _service.CreatePersonalCategoryAsync(new()
        {
            Name = "Hobbies"
        }, UserId);

        ResultAssert.IsSuccess(result);
    }

    [Test]
    public async Task AnInvalidCategoryNameIsRejectedWithoutTouchingTheDatabase()
    {
        Result result = await _service.CreatePersonalCategoryAsync(new()
        {
            Name = ""
        }, UserId);

        ResultAssert.HasError(
            result,
            nameof(CreateCategoryRequest.Name),
            Messages.Request("CategoryNameRequired")
        );
        Assert.That(_transactionManager.IsBegun, Is.False);
    }

    [Test]
    public async Task CreatingAGlobalCategoryStoresItWithoutOwner()
    {
        Result result = await _service.CreateGlobalCategoryAsync(new()
        {
            Name = "Utilities"
        });

        ResultAssert.IsSuccess(result);
        Assert.That(_categories.Created, Has.Count.EqualTo(1));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_categories.Created[0].Name, Is.EqualTo("Utilities"));
            Assert.That(_categories.Created[0].UserId, Is.Null);
            Assert.That(_transactionManager.IsCommitted, Is.True);
        }
    }

    [Test]
    public async Task TwoGlobalCategoriesCannotHaveTheSameName()
    {
        _categories.Seed(NewCategory("Utilities", null));

        Result result = await _service.CreateGlobalCategoryAsync(new()
        {
            Name = "Utilities"
        });

        ResultAssert.HasError(
            result,
            nameof(CreateCategoryRequest.Name),
            Messages.Service("CategoryNameAlreadyExists")
        );
        Assert.That(_categories.Created, Is.Empty);
    }

    [Test]
    public async Task ANewGlobalCategoryReplacesThePersonalCategoriesWithTheSameName()
    {
        Category personal = NewCategory("Utilities", UserId);
        Category otherUsersPersonal = NewCategory("Utilities", OtherUserId);
        Category unrelated = NewCategory("Hobbies", UserId);
        Transaction moved = NewTransaction(personal);
        Transaction otherUsersMoved = NewTransaction(otherUsersPersonal);
        Transaction untouched = NewTransaction(unrelated);
        _categories.Seed(personal, otherUsersPersonal, unrelated);
        _transactions.Seed(moved, otherUsersMoved, untouched);

        Result result = await _service.CreateGlobalCategoryAsync(new()
        {
            Name = "Utilities"
        });

        ResultAssert.IsSuccess(result);
        Category global = _categories.Created.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_categories.Deleted, Is.EquivalentTo([personal, otherUsersPersonal]));
            Assert.That(_categories.Entities, Is.EquivalentTo([unrelated, global]));
            Assert.That(moved.CategoryId, Is.EqualTo(global.Id));
            Assert.That(otherUsersMoved.CategoryId, Is.EqualTo(global.Id));
            Assert.That(untouched.CategoryId, Is.EqualTo(unrelated.Id));
            Assert.That(_transactions.Updated, Is.EquivalentTo([moved, otherUsersMoved]));
            Assert.That(_transactionManager.IsSaved, Is.True);
            Assert.That(_transactionManager.IsCommitted, Is.True);
        }
    }

    [Test]
    public async Task TheCategoryListContainsTheGlobalAndTheOwnPersonalCategories()
    {
        Category global = NewCategory("Groceries", null);
        Category own = NewCategory("Hobbies", UserId);
        _categories.Seed(global, own, NewCategory("Secret", OtherUserId));

        IReadOnlyList<CategoryResponse> categories = await _service.GetCategoriesAsync(UserId);

        Assert.That(categories, Has.Count.EqualTo(2));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(categories.Single(c => c.Id == global.Id).IsGlobal, Is.True);
            Assert.That(categories.Single(c => c.Id == own.Id).IsGlobal, Is.False);
            Assert.That(
                categories.Single(c => c.Id == own.Id).Name,
                Is.EqualTo("Hobbies")
            );
        }
    }

    [Test]
    public async Task AnUnusedGlobalCategoryCanBeDeleted()
    {
        Category global = NewCategory("Groceries", null);
        _categories.Seed(global);

        Result result = await _service.DeleteGlobalCategoryAsync(global.Id);

        ResultAssert.IsSuccess(result);
        Assert.That(_categories.Deleted, Is.EqualTo([global]));
    }

    [Test]
    public async Task AGlobalCategoryWithTransactionsCannotBeDeleted()
    {
        Category global = NewCategory("Groceries", null);
        _categories.Seed(global);
        _transactions.Seed(NewTransaction(global));

        Result result = await _service.DeleteGlobalCategoryAsync(global.Id);

        ResultAssert.HasGeneralError(result, Messages.Service("CategoryHasTransactions"));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_categories.Deleted, Is.Empty);
            Assert.That(_transactionManager.IsBegun, Is.False);
        }
    }

    [Test]
    public async Task APersonalCategoryCannotBeDeletedAsAGlobalOne()
    {
        Category personal = NewCategory("Hobbies", UserId);
        _categories.Seed(personal);

        Result result = await _service.DeleteGlobalCategoryAsync(personal.Id);

        ResultAssert.IsNotFound(result);
        Assert.That(_categories.Deleted, Is.Empty);
    }

    [Test]
    public async Task AnUnusedPersonalCategoryCanBeDeletedByItsOwner()
    {
        Category personal = NewCategory("Hobbies", UserId);
        _categories.Seed(personal);

        Result result = await _service.DeletePersonalCategoryAsync(personal.Id, UserId);

        ResultAssert.IsSuccess(result);
        Assert.That(_categories.Deleted, Is.EqualTo([personal]));
    }

    [Test]
    public async Task APersonalCategoryWithTransactionsCannotBeDeleted()
    {
        Category personal = NewCategory("Hobbies", UserId);
        _categories.Seed(personal);
        _transactions.Seed(NewTransaction(personal));

        Result result = await _service.DeletePersonalCategoryAsync(personal.Id, UserId);

        ResultAssert.HasGeneralError(result, Messages.Service("CategoryHasTransactions"));
        Assert.That(_categories.Deleted, Is.Empty);
    }

    [Test]
    public async Task ThePersonalCategoryOfAnotherUserCannotBeDeleted()
    {
        Category foreign = NewCategory("Hobbies", OtherUserId);
        _categories.Seed(foreign);

        Result result = await _service.DeletePersonalCategoryAsync(foreign.Id, UserId);

        ResultAssert.IsNotFound(result);
        Assert.That(_categories.Deleted, Is.Empty);
    }

    [Test]
    public async Task AGlobalCategoryCannotBeDeletedAsAPersonalOne()
    {
        Category global = NewCategory("Groceries", null);
        _categories.Seed(global);

        Result result = await _service.DeletePersonalCategoryAsync(global.Id, UserId);

        ResultAssert.IsNotFound(result);
        Assert.That(_categories.Deleted, Is.Empty);
    }

    [Test]
    public async Task RenamingAPersonalCategoryStoresTheTrimmedName()
    {
        Category personal = NewCategory("Hobbies", UserId);
        _categories.Seed(personal);

        Result result = await _service.UpdatePersonalCategoryNameAsync(personal.Id, new()
        {
            Name = " Sports "
        }, UserId);

        ResultAssert.IsSuccess(result);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(personal.Name, Is.EqualTo("Sports"));
            Assert.That(_transactionManager.IsCommitted, Is.True);
        }
    }

    [Test]
    public async Task APersonalCategoryCannotBeRenamedToTheNameOfAGlobalCategory()
    {
        Category personal = NewCategory("Hobbies", UserId);
        _categories.Seed(personal, NewCategory("Groceries", null));

        Result result = await _service.UpdatePersonalCategoryNameAsync(personal.Id, new()
        {
            Name = "Groceries"
        }, UserId);

        ResultAssert.HasError(
            result,
            nameof(UpdateCategoryNameRequest.Name),
            Messages.Service("CategoryNameAlreadyExists")
        );
        Assert.That(personal.Name, Is.EqualTo("Hobbies"));
    }

    [Test]
    public async Task APersonalCategoryCanKeepItsOwnName()
    {
        Category personal = NewCategory("Hobbies", UserId);
        _categories.Seed(personal);

        Result result = await _service.UpdatePersonalCategoryNameAsync(personal.Id, new()
        {
            Name = "Hobbies"
        }, UserId);

        ResultAssert.IsSuccess(result);
    }

    [Test]
    public async Task AGlobalCategoryCannotBeRenamedAsAPersonalOne()
    {
        Category global = NewCategory("Groceries", null);
        _categories.Seed(global);

        Result result = await _service.UpdatePersonalCategoryNameAsync(global.Id, new()
        {
            Name = "Food"
        }, UserId);

        ResultAssert.IsNotFound(result);
        Assert.That(global.Name, Is.EqualTo("Groceries"));
    }

    [Test]
    public async Task ThePersonalCategoryOfAnotherUserCannotBeRenamed()
    {
        Category foreign = NewCategory("Hobbies", OtherUserId);
        _categories.Seed(foreign);

        Result result = await _service.UpdatePersonalCategoryNameAsync(foreign.Id, new()
        {
            Name = "Mine"
        }, UserId);

        ResultAssert.IsNotFound(result);
        Assert.That(foreign.Name, Is.EqualTo("Hobbies"));
    }

    [Test]
    public async Task AGlobalCategoryCannotBeRenamedToTheNameOfAnotherGlobalCategory()
    {
        Category global = NewCategory("Groceries", null);
        _categories.Seed(global, NewCategory("Utilities", null));

        Result result = await _service.UpdateGlobalCategoryNameAsync(global.Id, new()
        {
            Name = "Utilities"
        });

        ResultAssert.HasError(
            result,
            nameof(UpdateCategoryNameRequest.Name),
            Messages.Service("CategoryNameAlreadyExists")
        );
        Assert.That(global.Name, Is.EqualTo("Groceries"));
    }

    [Test]
    public async Task RenamingAGlobalCategoryMergesThePersonalCategoriesWithTheNewName()
    {
        Category global = NewCategory("Food", null);
        Category personal = NewCategory("Groceries", UserId);
        Transaction moved = NewTransaction(personal);
        _categories.Seed(global, personal);
        _transactions.Seed(moved);

        Result result = await _service.UpdateGlobalCategoryNameAsync(global.Id, new()
        {
            Name = " Groceries "
        });

        ResultAssert.IsSuccess(result);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(global.Name, Is.EqualTo("Groceries"));
            Assert.That(_categories.Deleted, Is.EqualTo([personal]));
            Assert.That(moved.CategoryId, Is.EqualTo(global.Id));
            Assert.That(_transactionManager.IsCommitted, Is.True);
        }
    }

    [Test]
    public async Task AnUnknownGlobalCategoryCannotBeRenamed()
    {
        Result result = await _service.UpdateGlobalCategoryNameAsync(Guid.NewGuid(), new()
        {
            Name = "Anything"
        });

        ResultAssert.IsNotFound(result);
    }
}
