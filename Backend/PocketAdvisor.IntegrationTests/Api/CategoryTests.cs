using System.Net;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using PocketAdvisor.Enums;
using PocketAdvisor.IntegrationTests.Infrastructure;
using PocketAdvisor.Requests.Categories;
using PocketAdvisor.Responses.Accounts;
using PocketAdvisor.Responses.Categories;
using PocketAdvisor.Responses.Items;
using PocketAdvisor.Responses.Transactions;

namespace PocketAdvisor.IntegrationTests.Api;

[TestFixture]
public sealed class CategoryTests
{
    /// <summary>
    /// Lists the categories visible to the user.
    /// </summary>
    /// <param name="user">The user whose categories are listed.</param>
    /// <returns>The categories visible to the user.</returns>
    private static Task<List<CategoryResponse>> GetCategoriesAsync(TestUser user)
    {
        return TestApi.GetAsync<List<CategoryResponse>>(user.Client, Routes.Categories);
    }

    /// <summary>
    /// Creates an account and an item for the user and
    /// a transaction of them in the given category.
    /// </summary>
    /// <param name="user">The owner of the data.</param>
    /// <param name="categoryId">The category of the transaction.</param>
    /// <returns>The created transaction.</returns>
    private static async Task<TransactionResponse> CreateTransactionInCategoryAsync(TestUser user,
        Guid categoryId)
    {
        AccountResponse account = await TestApi.CreateAccountAsync(user, TestApi.NewName("Account"));
        ItemResponse item = await TestApi.CreateItemAsync(user, TestApi.NewName("Item"));

        return await TestApi.CreateTransactionAsync(
            user,
            TestApi.Transaction(
                categoryId,
                account.Id,
                null,
                TestApi.Line(item.Id, 10m)
            )
        );
    }

    [Test]
    public async Task APersonalCategoryIsOnlyVisibleToItsOwner()
    {
        using TestUser owner = await TestApi.CreateUserAsync();
        using TestUser otherUser = await TestApi.CreateUserAsync();
        string name = TestApi.NewName("Hobby");

        CategoryResponse category = await TestApi.CreatePersonalCategoryAsync(owner, name);

        List<CategoryResponse> otherUsersCategories = await GetCategoriesAsync(otherUser);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(category.IsGlobal, Is.False);
            Assert.That(
                otherUsersCategories.Select(c => c.Id),
                Does.Not.Contain(category.Id)
            );
        }
    }

    [Test]
    public async Task OnlyAdministratorsCanCreateGlobalCategoriesWhichEveryoneSees()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        using TestUser administrator = await TestApi.CreateUserAsync(EUserRole.Administrator);
        string name = TestApi.NewName("Global");
        CreateCategoryRequest request = new()
        {
            Name = name
        };

        using HttpResponseMessage asUser = await user.Client.PostAsJsonAsync(
            Routes.GlobalCategories,
            request
        );
        Assert.That(asUser.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));

        await TestApi.CreateGlobalCategoryAsync(administrator, name);

        CategoryResponse seenByUser = (await GetCategoriesAsync(user))
            .Single(c => c.Name == name);
        Assert.That(seenByUser.IsGlobal, Is.True);
    }

    [Test]
    public async Task APersonalCategoryCannotTakeTheNameOfAGlobalCategory()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        using TestUser administrator = await TestApi.CreateUserAsync(EUserRole.Administrator);
        string name = TestApi.NewName("Taxes");
        await TestApi.CreateGlobalCategoryAsync(administrator, name);

        using HttpResponseMessage response = await user.Client.PostAsJsonAsync(
            Routes.PersonalCategories,
            new CreateCategoryRequest
            {
                Name = name
            }
        );

        await HttpAssert.HasValidationErrorAsync(
            response,
            nameof(CreateCategoryRequest.Name),
            Messages.Service("CategoryNameAlreadyExists")
        );
    }

    [Test]
    public async Task ConcurrentRequestsCannotCreateTwoGlobalCategoriesWithTheSameName()
    {
        const int RequestCount = 5;
        using TestUser user = await TestApi.CreateUserAsync();
        using TestUser administrator = await TestApi.CreateUserAsync(EUserRole.Administrator);
        string name = TestApi.NewName("Utilities");
        CreateCategoryRequest request = new()
        {
            Name = name
        };

        Task<HttpResponseMessage>[] requests = new Task<HttpResponseMessage>[RequestCount];
        for (int i = 0; i < RequestCount; i++)
        {
            requests[i] = administrator.Client.PostAsJsonAsync(Routes.GlobalCategories, request);
        }

        HttpResponseMessage[] responses = await Task.WhenAll(requests);

        try
        {
            List<CategoryResponse> categories = await GetCategoriesAsync(user);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(
                    responses.Count(r => r.IsSuccessStatusCode),
                    Is.EqualTo(1)
                );
                Assert.That(
                    categories.Count(c => c.Name == name),
                    Is.EqualTo(1)
                );
            }
        }
        finally
        {
            foreach (HttpResponseMessage response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Test]
    public async Task ANewGlobalCategoryAbsorbsThePersonalCategoriesOfTheSameNameWithTheirTransactions()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        using TestUser administrator = await TestApi.CreateUserAsync(EUserRole.Administrator);
        string name = TestApi.NewName("Pets");
        CategoryResponse personal = await TestApi.CreatePersonalCategoryAsync(user, name);
        TransactionResponse transaction = await CreateTransactionInCategoryAsync(user, personal.Id);

        CategoryResponse global = await TestApi.CreateGlobalCategoryAsync(administrator, name);

        List<CategoryResponse> categoriesOfUser = (await GetCategoriesAsync(user))
            .Where(c => c.Name == name)
            .ToList();
        Guid categoryOfTransaction = await TestDatabase.QueryAsync(context =>
            context.Transactions.Where(t => t.Id == transaction.Id)
                .Select(t => t.CategoryId)
                .SingleAsync()
        );
        bool personalStillExists = await TestDatabase.QueryAsync(context =>
            context.Categories.AnyAsync(c => c.Id == personal.Id)
        );
        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                categoriesOfUser.Select(c => c.Id),
                Is.EquivalentTo([global.Id])
            );
            Assert.That(categoryOfTransaction, Is.EqualTo(global.Id));
            Assert.That(personalStillExists, Is.False);
        }
    }

    [Test]
    public async Task ACategoryWithTransactionsCannotBeDeletedUntilTheyAreGone()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        CategoryResponse category = await TestApi.CreatePersonalCategoryAsync(user, "Travel");
        TransactionResponse transaction = await CreateTransactionInCategoryAsync(user, category.Id);

        using HttpResponseMessage blocked = await user.Client.DeleteAsync(
            Routes.PersonalCategory(category.Id)
        );
        await HttpAssert.HasErrorMessageAsync(
            blocked,
            Messages.Service("CategoryHasTransactions")
        );

        await TestApi.ExpectAsync(
            user.Client.DeleteAsync(Routes.Transaction(transaction.Id)),
            HttpStatusCode.NoContent
        );
        await TestApi.ExpectAsync(
            user.Client.DeleteAsync(Routes.PersonalCategory(category.Id)),
            HttpStatusCode.NoContent
        );

        Assert.That(
            (await GetCategoriesAsync(user)).Select(c => c.Id),
            Does.Not.Contain(category.Id)
        );
    }

    [Test]
    public async Task AdministratorsCanRenameAndDeleteGlobalCategoriesButUsersCannot()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        using TestUser administrator = await TestApi.CreateUserAsync(EUserRole.Administrator);
        CategoryResponse global = await TestApi.CreateGlobalCategoryAsync(
            administrator,
            TestApi.NewName("Gifts")
        );
        string newName = TestApi.NewName("Presents");
        UpdateCategoryNameRequest rename = new()
        {
            Name = newName
        };

        using HttpResponseMessage renameAsUser = await user.Client.PatchAsJsonAsync(
            Routes.GlobalCategoryName(global.Id),
            rename
        );
        using HttpResponseMessage deleteAsUser = await user.Client.DeleteAsync(
            Routes.GlobalCategory(global.Id)
        );
        using HttpResponseMessage deleteAsPersonal = await user.Client.DeleteAsync(
            Routes.PersonalCategory(global.Id)
        );
        using (Assert.EnterMultipleScope())
        {
            Assert.That(renameAsUser.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(deleteAsUser.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(deleteAsPersonal.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }

        await TestApi.ExpectAsync(
            administrator.Client.PatchAsJsonAsync(
                Routes.GlobalCategoryName(global.Id), rename
            ),
            HttpStatusCode.NoContent
        );
        Assert.That(
            (await GetCategoriesAsync(user)).Single(c => c.Id == global.Id).Name,
            Is.EqualTo(newName)
        );

        await TestApi.ExpectAsync(
            administrator.Client.DeleteAsync(Routes.GlobalCategory(global.Id)),
            HttpStatusCode.NoContent
        );
        Assert.That(
            (await GetCategoriesAsync(user)).Select(c => c.Id),
            Does.Not.Contain(global.Id)
        );
    }
}
