using System.Net;
using NUnit.Framework;
using PocketAdvisor.Enums;
using PocketAdvisor.IntegrationTests.Infrastructure;
using PocketAdvisor.Requests.Items;
using PocketAdvisor.Responses.Items;

namespace PocketAdvisor.IntegrationTests.Api;

[TestFixture]
public sealed class ItemTests
{
    /// <summary>
    /// Lists the items of the user.
    /// </summary>
    /// <param name="user">The user whose items are listed.</param>
    /// <returns>The items of the user.</returns>
    private static Task<List<ItemResponse>> GetItemsAsync(TestUser user)
    {
        return TestApi.GetAsync<List<ItemResponse>>(user.Client, Routes.Items);
    }

    [Test]
    public async Task ACreatedItemIsListedWithItsUnitCategory()
    {
        using TestUser user = await TestApi.CreateUserAsync();

        ItemResponse item = await TestApi.CreateItemAsync(user, "Milk", EUnitCategory.Volume);

        Assert.That(item.UnitCategory, Is.EqualTo(EUnitCategory.Volume));
    }

    [Test]
    public async Task ItemNamesAreUniquePerUserOnly()
    {
        using TestUser user = await TestApi.CreateUserAsync();
        using TestUser otherUser = await TestApi.CreateUserAsync();
        await TestApi.CreateItemAsync(user, "Coffee");

        using HttpResponseMessage duplicate = await user.Client
            .PostAsJsonAsync(Routes.Items, new CreateItemRequest
            {
                Name = "Coffee",
                UnitCategory = EUnitCategory.Mass
            });

        await HttpAssert.HasValidationErrorAsync(
            duplicate,
            nameof(CreateItemRequest.Name),
            Messages.Service("ItemNameAlreadyExists")
        );
        ItemResponse otherUsersCoffee = await TestApi.CreateItemAsync(otherUser, "Coffee");
        Assert.That(otherUsersCoffee.Name, Is.EqualTo("Coffee"));
    }

    [Test]
    public async Task AnItemCanBeRenamedAndDeletedOnlyByItsOwner()
    {
        using TestUser owner = await TestApi.CreateUserAsync();
        using TestUser otherUser = await TestApi.CreateUserAsync();
        ItemResponse item = await TestApi.CreateItemAsync(owner, "Bread");
        UpdateItemNameRequest rename = new()
        {
            Name = "Rye bread"
        };

        using HttpResponseMessage renameByOther = await otherUser.Client.PatchAsJsonAsync(
            Routes.ItemName(item.Id),
            rename
        );
        using HttpResponseMessage deleteByOther = await otherUser.Client.DeleteAsync(
            Routes.Item(item.Id)
        );
        using (Assert.EnterMultipleScope())
        {
            Assert.That(renameByOther.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(deleteByOther.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(await GetItemsAsync(otherUser), Is.Empty);
        }

        await TestApi.ExpectAsync(
            owner.Client.PatchAsJsonAsync(Routes.ItemName(item.Id), rename),
            HttpStatusCode.NoContent
        );
        Assert.That(
            (await GetItemsAsync(owner)).Single(i => i.Id == item.Id).Name,
            Is.EqualTo("Rye bread")
        );

        await TestApi.ExpectAsync(
            owner.Client.DeleteAsync(Routes.Item(item.Id)),
            HttpStatusCode.NoContent
        );
        Assert.That(await GetItemsAsync(owner), Is.Empty);
    }
}
