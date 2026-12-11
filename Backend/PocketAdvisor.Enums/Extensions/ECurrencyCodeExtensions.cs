namespace PocketAdvisor.Enums.Extensions;

/// <summary>
/// The extensions methods for the <see cref="ECurrencyCode" /> enum.
/// </summary>
public static class ECurrencyCodeExtensions
{
    #region GetIsoCode

    /// <summary>
    /// Gets the standard ISO 4217 code of the currency code.
    /// </summary>
    /// <param name="currencyCode">The currency code.</param>
    /// <returns>The ISO 4217 code of the currency code.</returns>
    public static string GetIsoCode(this ECurrencyCode currencyCode)
    {
        return currencyCode.ToString().ToUpperInvariant();
    }

    #endregion

    #region TryParseCurrencyCode

    /// <summary>
    /// Converts the standard ISO 4217 code of a currency to the
    /// matching <see cref="ECurrencyCode" /> value.
    /// </summary>
    /// <param name="isoCode">The three-letter ISO 4217 code of the currency.</param>
    /// <param name="currencyCode">
    /// The matching currency code if the conversion succeeded, <see langword="default" /> otherwise.
    /// </param>
    /// <returns>
    /// <see langword="true" />, if the code belongs to a supported
    /// currency, <see langword="false" /> otherwise.
    /// </returns>
    public static bool TryParseCurrencyCode(this string? isoCode, out ECurrencyCode currencyCode)
    {
        if (isoCode is null || isoCode.Length != 3 || !isoCode.All(char.IsAsciiLetter))
        {
            currencyCode = default;
            return false;
        }

        if (Enum.TryParse(isoCode, ignoreCase: true, out currencyCode) && Enum.IsDefined(currencyCode))
        {
            return true;
        }

        currencyCode = default;
        return false;
    }

    #endregion
}
