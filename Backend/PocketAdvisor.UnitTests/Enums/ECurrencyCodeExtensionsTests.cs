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
}
