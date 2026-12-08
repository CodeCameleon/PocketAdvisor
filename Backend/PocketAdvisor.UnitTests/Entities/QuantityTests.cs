using NUnit.Framework;
using PocketAdvisor.Entities.ValueObjects;
using PocketAdvisor.Enums;

namespace PocketAdvisor.UnitTests.Entities;

[TestFixture]
public sealed class QuantityTests
{
    [Test]
    public void SameUnitQuantitiesAreComparedByValue()
    {
        Quantity smaller = new(1.5m, EUnit.Kilogram);
        Quantity larger = new(2m, EUnit.Kilogram);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(smaller, Is.LessThan(larger));
            Assert.That(larger, Is.GreaterThan(smaller));
            Assert.That(smaller.CompareTo(larger), Is.Negative);
            Assert.That(smaller, Is.EqualTo(new Quantity(1.5m, EUnit.Kilogram)));
            Assert.That(smaller, Is.Not.EqualTo(larger));
        }
    }

    [TestCase(1, EUnit.Kilometer, 1000, EUnit.Meter)]
    [TestCase(1, EUnit.Meter, 100, EUnit.Centimeter)]
    [TestCase(1, EUnit.Kilogram, 1000, EUnit.Gram)]
    [TestCase(1, EUnit.Tonne, 1000000, EUnit.Gram)]
    [TestCase(1, EUnit.Liter, 1000, EUnit.Milliliter)]
    [TestCase(1, EUnit.Hour, 3600, EUnit.Second)]
    [TestCase(1, EUnit.Day, 24, EUnit.Hour)]
    [TestCase(1, EUnit.KilowattHour, 3600, EUnit.Kilojoule)]
    [TestCase(1, EUnit.Gigabyte, 1024, EUnit.Megabyte)]
    [TestCase(1, EUnit.Megabyte, 1024, EUnit.Kilobyte)]
    [TestCase(1, EUnit.Kilobyte, 1024, EUnit.Byte)]
    [TestCase(1, EUnit.Hectare, 10000, EUnit.SquareMeter)]
    public void EquivalentQuantitiesInDifferentUnitsAreEqual(decimal value, EUnit unit,
        decimal otherValue, EUnit otherUnit)
    {
        Quantity quantity = new(value, unit);
        Quantity other = new(otherValue, otherUnit);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(quantity, Is.EqualTo(other), "quantity.Equals(other)");
            Assert.That(other, Is.EqualTo(quantity), "other.Equals(quantity)");
            Assert.That(
                quantity.GetHashCode(),
                Is.EqualTo(other.GetHashCode()),
                "Equal quantities must have the same hash code."
            );
        }
    }

    [Test]
    public void EqualQuantitiesCanBeFoundInAHashSetRegardlessOfUnit()
    {
        HashSet<Quantity> quantities = [new(2.5m, EUnit.Kilometer)];

        Assert.That(quantities, Does.Contain(new Quantity(2500m, EUnit.Meter)));
    }

    [Test]
    public void QuantitiesInDifferentUnitsOfTheSameCategoryAreOrderedByTheirSize()
    {
        Quantity kilometer = new(1m, EUnit.Kilometer);
        Quantity almostKilometer = new(999m, EUnit.Meter);
        Quantity overKilometer = new(1001m, EUnit.Meter);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(kilometer, Is.GreaterThan(almostKilometer));
            Assert.That(kilometer, Is.LessThan(overKilometer));
            Assert.That(new Quantity(500m, EUnit.Gram), Is.LessThan(new Quantity(1m, EUnit.Kilogram)));
            Assert.That(new Quantity(90m, EUnit.Minute), Is.GreaterThan(new Quantity(1m, EUnit.Hour)));
        }
    }

    [Test]
    public void ComparisonOperatorsIncludeEquality()
    {
        Quantity kilometer = new(1m, EUnit.Kilometer);
        Quantity meters = new(1000m, EUnit.Meter);

        using (Assert.EnterMultipleScope())
        {
#pragma warning disable NUnit2043
            Assert.That(kilometer <= meters, Is.True);
            Assert.That(kilometer >= meters, Is.True);
            Assert.That(kilometer < meters, Is.False);
            Assert.That(kilometer > meters, Is.False);
#pragma warning restore NUnit2043
        }
    }

    [Test]
    public void QuantitiesOfDifferentCategoriesAreNotEqual()
    {
        Quantity mass = new(1m, EUnit.Kilogram);
        Quantity length = new(1m, EUnit.Meter);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(mass, Is.Not.EqualTo(length));
            Assert.That(length, Is.Not.EqualTo(mass));
        }
    }

    [Test]
    public void ComparingQuantitiesOfDifferentCategoriesThrows()
    {
        Quantity mass = new(1m, EUnit.Kilogram);
        Quantity length = new(1m, EUnit.Meter);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(() => mass.CompareTo(length), Throws.InvalidOperationException);
            Assert.That(() => mass < length, Throws.InvalidOperationException);
        }
    }

    [Test]
    public void PiecesAreComparedByValue()
    {
        Quantity two = new(2m, EUnit.Piece);
        Quantity three = new(3m, EUnit.Piece);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(two, Is.LessThan(three));
            Assert.That(two, Is.EqualTo(new Quantity(2m, EUnit.Piece)));
            Assert.That(
                two.GetHashCode(),
                Is.EqualTo(new Quantity(2m, EUnit.Piece).GetHashCode())
            );
        }
    }

    [Test]
    public void PiecesCannotBeComparedWithOtherUnits()
    {
        Quantity pieces = new(1m, EUnit.Piece);
        Quantity mass = new(1m, EUnit.Kilogram);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(pieces, Is.Not.EqualTo(mass));
            Assert.That(mass, Is.Not.EqualTo(pieces));
            Assert.That(() => pieces.CompareTo(mass), Throws.InvalidOperationException);
            Assert.That(() => mass.CompareTo(pieces), Throws.InvalidOperationException);
        }
    }

    [Test]
    public void NullIsSmallerThanAnyQuantityAndEqualOnlyToNull()
    {
        Quantity quantity = new(0m, EUnit.Meter);
        Quantity? missing = null;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(quantity.CompareTo(missing), Is.Positive);
            Assert.That(quantity, Is.Not.EqualTo(missing));

#pragma warning disable NUnit2043
            Assert.That(quantity > missing, Is.True);
            Assert.That(missing < quantity, Is.True);
            Assert.That(missing <= quantity, Is.True);
            Assert.That(missing > quantity, Is.False);
            Assert.That(missing <= null, Is.True);
            Assert.That(missing >= null, Is.True);
#pragma warning restore NUnit2043
        }
    }

    [Test]
    [SetCulture("hu-HU")]
    public void ToStringUsesTheInvariantCulture()
    {
        Quantity quantity = new(1.5m, EUnit.Kilogram);

        Assert.That(quantity.ToString(), Is.EqualTo("1.5 Kilogram"));
    }
}
