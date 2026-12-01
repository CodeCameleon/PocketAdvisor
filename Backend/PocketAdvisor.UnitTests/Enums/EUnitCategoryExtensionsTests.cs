using System.Globalization;
using NUnit.Framework;
using PocketAdvisor.Enums;
using PocketAdvisor.Enums.Extensions;

namespace PocketAdvisor.UnitTests.Enums;

[TestFixture]
public sealed class EUnitCategoryExtensionsTests
{
    [TestCase(EUnit.Piece, EUnitCategory.Uncategorized)]
    [TestCase(EUnit.Millimeter, EUnitCategory.Length)]
    [TestCase(EUnit.Kilometer, EUnitCategory.Length)]
    [TestCase(EUnit.Milligram, EUnitCategory.Mass)]
    [TestCase(EUnit.Tonne, EUnitCategory.Mass)]
    [TestCase(EUnit.SquareMeter, EUnitCategory.Area)]
    [TestCase(EUnit.Hectare, EUnitCategory.Area)]
    [TestCase(EUnit.Milliliter, EUnitCategory.Volume)]
    [TestCase(EUnit.CubicMeter, EUnitCategory.Volume)]
    [TestCase(EUnit.Second, EUnitCategory.Time)]
    [TestCase(EUnit.Year, EUnitCategory.Time)]
    [TestCase(EUnit.Joule, EUnitCategory.Energy)]
    [TestCase(EUnit.KilowattHour, EUnitCategory.Energy)]
    [TestCase(EUnit.Byte, EUnitCategory.DataSize)]
    [TestCase(EUnit.Terabyte, EUnitCategory.DataSize)]
    public void EveryUnitBelongsToItsCategory(EUnit unit, EUnitCategory expectedCategory)
    {
        Assert.That(unit.GetUnitCategory(), Is.EqualTo(expectedCategory));
    }

    [Test]
    public void EveryUnitIsListedInExactlyOneCategory()
    {
        List<EUnit> listedUnits = Enum.GetValues<EUnitCategory>().SelectMany(category =>
            category.GetCategoryUnitList()
        ).ToList();

        Assert.That(listedUnits, Is.EquivalentTo(Enum.GetValues<EUnit>()));
    }

    [Test]
    public void TheCategoryUnitListContainsTheUnitsOfThatCategoryOnly()
    {
        Assert.That(EUnitCategory.Length.GetCategoryUnitList(), Is.EquivalentTo([
            EUnit.Millimeter, EUnit.Centimeter, EUnit.Meter, EUnit.Kilometer
        ]));
    }

    [TestCase(EUnitCategory.Length, EUnit.Meter)]
    [TestCase(EUnitCategory.Mass, EUnit.Kilogram)]
    [TestCase(EUnitCategory.Area, EUnit.SquareMeter)]
    [TestCase(EUnitCategory.Volume, EUnit.Liter)]
    [TestCase(EUnitCategory.Time, EUnit.Second)]
    [TestCase(EUnitCategory.Energy, EUnit.Joule)]
    [TestCase(EUnitCategory.DataSize, EUnit.Megabyte)]
    public void EveryMeasurableCategoryHasABaseUnitInThatCategory(EUnitCategory category, EUnit expectedBaseUnit)
    {
        EUnit baseUnit = category.GetBaseUnit();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(baseUnit, Is.EqualTo(expectedBaseUnit));
            Assert.That(baseUnit.GetUnitCategory(), Is.EqualTo(category));
            Assert.That(baseUnit.GetUnitFactor(baseUnit), Is.EqualTo(1m));
        }
    }

    [Test]
    public void UncategorizedHasNoBaseUnit()
    {
        Assert.That(() => EUnitCategory.Uncategorized.GetBaseUnit(), Throws.ArgumentException);
    }

    [Test]
    public void EveryCategorizedUnitCanBeConvertedToTheBaseUnitOfItsCategory()
    {
        IEnumerable<EUnit> categorizedUnits = Enum.GetValues<EUnit>().Where(unit =>
            unit.GetUnitCategory() != EUnitCategory.Uncategorized
        );

        using (Assert.EnterMultipleScope())
        {
            foreach (EUnit unit in categorizedUnits)
            {
                EUnit baseUnit = unit.GetUnitCategory().GetBaseUnit();

                Assert.That(() => unit.GetUnitFactor(baseUnit), Throws.Nothing, unit.ToString());
            }
        }
    }

    [TestCase(EUnit.Kilometer, EUnit.Meter, "1000")]
    [TestCase(EUnit.Meter, EUnit.Kilometer, "0.001")]
    [TestCase(EUnit.Centimeter, EUnit.Millimeter, "10")]
    [TestCase(EUnit.Tonne, EUnit.Gram, "1000000")]
    [TestCase(EUnit.Hour, EUnit.Minute, "60")]
    [TestCase(EUnit.Year, EUnit.Month, "12")]
    [TestCase(EUnit.CubicMeter, EUnit.Liter, "1000")]
    [TestCase(EUnit.Gigabyte, EUnit.Megabyte, "1024")]
    [TestCase(EUnit.Terabyte, EUnit.Gigabyte, "1024")]
    public void TheFactorConvertsAValueOfTheFirstUnitToTheSecond(EUnit source, EUnit target, string expectedFactor)
    {
        decimal expected = decimal.Parse(expectedFactor, CultureInfo.InvariantCulture);

        Assert.That(source.GetUnitFactor(target), Is.EqualTo(expected));
    }

    [TestCase(EUnit.Meter, EUnit.Kilogram)]
    [TestCase(EUnit.Liter, EUnit.SquareMeter)]
    [TestCase(EUnit.Second, EUnit.Joule)]
    public void ConvertingBetweenCategoriesThrows(EUnit source, EUnit target)
    {
        Assert.That(() => source.GetUnitFactor(target), Throws.ArgumentException);
    }

    [TestCase(EUnit.Piece, EUnit.Piece)]
    [TestCase(EUnit.Piece, EUnit.Kilogram)]
    [TestCase(EUnit.Kilogram, EUnit.Piece)]
    public void UncategorizedUnitsCannotBeConverted(EUnit source, EUnit target)
    {
        Assert.That(() => source.GetUnitFactor(target), Throws.ArgumentException);
    }
}
