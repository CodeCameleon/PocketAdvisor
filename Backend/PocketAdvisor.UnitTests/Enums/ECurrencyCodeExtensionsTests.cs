using NUnit.Framework;
using PocketAdvisor.Enums;
using PocketAdvisor.Enums.Extensions;

namespace PocketAdvisor.UnitTests.Enums;

[TestFixture]
public sealed class ECurrencyCodeExtensionsTests
{
    [TestCase(ECurrencyCode.Huf, "HUF")]
    [TestCase(ECurrencyCode.Eur, "EUR")]
    public void TheIsoCodeIsTheUpperCaseCurrencyName(ECurrencyCode currencyCode, string expectedIsoCode)
    {
        Assert.That(currencyCode.GetIsoCode(), Is.EqualTo(expectedIsoCode));
    }

    [Test]
    [SetCulture("tr-TR")]
    [SetUICulture("tr-TR")]
    public void EveryIsoCodeHasThreeLatinCapitalLettersInAnyCulture()
    {
        // The Turkish culture has a special case for the letter "i"
        // which can cause issues with string comparisons. This test
        // ensures that the ISO code is always three uppercase Latin
        // letters, regardless of the current culture.

        using (Assert.EnterMultipleScope())
        {
            foreach (ECurrencyCode currencyCode in Enum.GetValues<ECurrencyCode>())
            {
                Assert.That(
                    currencyCode.GetIsoCode(),
                    Does.Match("^[A-Z]{3}$"),
                    currencyCode.ToString()
                );
            }
        }
    }

    [TestCase("HUF", ECurrencyCode.Huf)]
    [TestCase("eur", ECurrencyCode.Eur)]
    [TestCase("Usd", ECurrencyCode.Usd)]
    public void AnIsoCodeIsParsedRegardlessOfItsCase(string isoCode, ECurrencyCode expectedCurrencyCode)
    {
        bool parsed = isoCode.TryParseCurrencyCode(out ECurrencyCode currencyCode);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(parsed, Is.True);
            Assert.That(currencyCode, Is.EqualTo(expectedCurrencyCode));
        }
    }

    [Test]
    [SetCulture("tr-TR")]
    [SetUICulture("tr-TR")]
    public void EveryIsoCodeIsParsedBackToItsCurrencyInAnyCulture()
    {
        using (Assert.EnterMultipleScope())
        {
            foreach (ECurrencyCode currencyCode in Enum.GetValues<ECurrencyCode>())
            {
                bool parsed = currencyCode.GetIsoCode().TryParseCurrencyCode(out ECurrencyCode result);

                Assert.That(parsed, Is.True, currencyCode.ToString());
                Assert.That(result, Is.EqualTo(currencyCode), currencyCode.ToString());
            }
        }
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("HU")]
    [TestCase("HUFF")]
    [TestCase("978")]
    [TestCase("8")]
    [TestCase("HUF,EUR")]
    [TestCase(" HUF")]
    [TestCase("XAU")]
    [TestCase("HÜF")]
    public void AnInvalidOrUnsupportedIsoCodeIsRejected(string? isoCode)
    {
        bool parsed = isoCode.TryParseCurrencyCode(out ECurrencyCode currencyCode);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(parsed, Is.False);
            Assert.That(currencyCode, Is.Default);
        }
    }
}
