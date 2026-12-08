using FluentResults;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using PocketAdvisor.Entities;
using PocketAdvisor.Enums;
using PocketAdvisor.Requests.Items;
using PocketAdvisor.Responses.Items;
using PocketAdvisor.Services.Implementations;
using PocketAdvisor.UnitTests.Fakes;
using PocketAdvisor.UnitTests.Helpers;

namespace PocketAdvisor.UnitTests.Services;

[TestFixture]
public sealed class ItemServiceTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    private static readonly Guid OtherUserId = Guid.NewGuid();

    private FakeItemRepository _items = null!;

    private FakeTransactionManager _transactionManager = null!;

    private ItemService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _items = new();
        _transactionManager = new();
        _service = new(
            NullLogger<ItemService>.Instance,
            _transactionManager,
            _items,
            new CreateItemRequestValidator(),
            new UpdateItemNameRequestValidator()
        );
    }

    [TearDown]
    public async Task TearDown()
    {
        await _transactionManager.DisposeAsync();
    }

    /// <summary>
    /// Creates a new item with the specified name, owner and unit category.
    /// </summary>
    /// <param name="name">The name of the item.</param>
    /// <param name="userId">The ID of the user who owns the item.</param>
    /// <param name="unitCategory">The unit category the item is measured in.</param>
    /// <returns>The new item.</returns>
    private static Item NewItem(string name, Guid userId, EUnitCategory unitCategory = EUnitCategory.Mass)
    {
        return new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            UnitCategory = unitCategory,
            UserId = userId
        };
    }

    [Test]
    public async Task CreatingAnItemStoresItForTheUser()
    {
        Result result = await _service.CreateItemAsync(new()
        {
            Name = " Milk ",
            UnitCategory = EUnitCategory.Volume
        }, UserId);

        ResultAssert.IsSuccess(result);
        Assert.That(_items.Created, Has.Count.EqualTo(1));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_items.Created[0].Name, Is.EqualTo("Milk"));
            Assert.That(_items.Created[0].UnitCategory, Is.EqualTo(EUnitCategory.Volume));
            Assert.That(_items.Created[0].UserId, Is.EqualTo(UserId));
            Assert.That(_transactionManager.IsCommitted, Is.True);
        }
    }

    [Test]
    public async Task AnInvalidItemIsRejectedWithoutTouchingTheDatabase()
    {
        Result result = await _service.CreateItemAsync(new()
        {
            Name = "Milk"
        }, UserId);

        ResultAssert.HasError(
            result,
            nameof(CreateItemRequest.UnitCategory),
            Messages.Request("ItemUnitCategoryRequired")
        );

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_items.Created, Is.Empty);
            Assert.That(_transactionManager.IsBegun, Is.False);
        }
    }

    [Test]
    public async Task AUserCannotHaveTwoItemsWithTheSameName()
    {
        _items.Seed(NewItem("Milk", UserId));

        Result result = await _service.CreateItemAsync(new()
        {
            Name = "Milk",
            UnitCategory = EUnitCategory.Volume
        }, UserId);

        ResultAssert.HasError(
            result,
            nameof(CreateItemRequest.Name),
            Messages.Service("ItemNameAlreadyExists")
        );
        Assert.That(_items.Created, Is.Empty);
    }

    [Test]
    public async Task DifferentUsersMayUseTheSameItemName()
    {
        _items.Seed(NewItem("Milk", OtherUserId));

        Result result = await _service.CreateItemAsync(new()
        {
            Name = "Milk",
            UnitCategory = EUnitCategory.Volume
        }, UserId);

        ResultAssert.IsSuccess(result);
    }

    [Test]
    public async Task TheItemListContainsOnlyTheItemsOfTheUser()
    {
        Item own = NewItem("Milk", UserId, EUnitCategory.Volume);
        _items.Seed(own, NewItem("Bread", OtherUserId));

        IReadOnlyList<ItemResponse> items = await _service.GetItemsAsync(UserId);

        Assert.That(items, Has.Count.EqualTo(1));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(items[0].Id, Is.EqualTo(own.Id));
            Assert.That(items[0].Name, Is.EqualTo("Milk"));
            Assert.That(items[0].UnitCategory, Is.EqualTo(EUnitCategory.Volume));
        }
    }

    [Test]
    public async Task DeletingAnOwnItemRemovesIt()
    {
        Item item = NewItem("Milk", UserId);
        _items.Seed(item);

        Result result = await _service.DeleteItemAsync(item.Id, UserId);

        ResultAssert.IsSuccess(result);
        Assert.That(_items.Deleted, Is.EqualTo([item]));
    }

    [Test]
    public async Task TheItemOfAnotherUserCannotBeDeleted()
    {
        Item item = NewItem("Milk", OtherUserId);
        _items.Seed(item);

        Result result = await _service.DeleteItemAsync(item.Id, UserId);

        ResultAssert.IsNotFound(result);
        Assert.That(_items.Deleted, Is.Empty);
    }

    [Test]
    public async Task RenamingAnItemStoresTheTrimmedName()
    {
        Item item = NewItem("Milk", UserId);
        _items.Seed(item);

        Result result = await _service.UpdateItemNameAsync(item.Id, new()
        {
            Name = " Oat milk "
        }, UserId);

        ResultAssert.IsSuccess(result);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(item.Name, Is.EqualTo("Oat milk"));
            Assert.That(_transactionManager.IsCommitted, Is.True);
        }
    }

    [Test]
    public async Task AnItemCannotBeRenamedToTheNameOfAnotherOwnItem()
    {
        Item item = NewItem("Milk", UserId);
        _items.Seed(item, NewItem("Bread", UserId));

        Result result = await _service.UpdateItemNameAsync(item.Id, new()
        {
            Name = "Bread"
        }, UserId);

        ResultAssert.HasError(
            result,
            nameof(UpdateItemNameRequest.Name),
            Messages.Service("ItemNameAlreadyExists")
        );
        Assert.That(item.Name, Is.EqualTo("Milk"));
    }

    [Test]
    public async Task AnItemCanKeepItsOwnName()
    {
        Item item = NewItem("Milk", UserId);
        _items.Seed(item);

        Result result = await _service.UpdateItemNameAsync(item.Id, new()
        {
            Name = "Milk"
        }, UserId);

        ResultAssert.IsSuccess(result);
    }

    [Test]
    public async Task TheItemOfAnotherUserCannotBeRenamed()
    {
        Item item = NewItem("Milk", OtherUserId);
        _items.Seed(item);

        Result result = await _service.UpdateItemNameAsync(item.Id, new()
        {
            Name = "Mine"
        }, UserId);

        ResultAssert.IsNotFound(result);
        Assert.That(item.Name, Is.EqualTo("Milk"));
    }
}
