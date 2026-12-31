using System;
using System.Globalization;

namespace Project_SICC.Data;

// User-defined estimate, not a statutory tax calculation or VAT engine.
internal static class ClientTaxRules
{
    internal const decimal DefaultRate = 19m;

    internal static decimal ParseRate(string? input)
    {
        const NumberStyles styles = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign |
                                    NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite;
        if ((!decimal.TryParse(input, styles, CultureInfo.InvariantCulture, out var rate) &&
             !decimal.TryParse(input, styles, CultureInfo.GetCultureInfo("pl-PL"), out rate)) ||
            rate < 0 || rate > 100 || decimal.Round(rate, 4) != rate)
            throw new CatalogValidationException("Tax rate must be between 0 and 100%, with at most four decimal places.");
        return rate;
    }

    internal static decimal Resolve(decimal revenue, bool calculate, string? rateText, string? amountText)
    {
        CatalogRules.ValidateMoney(revenue, "Revenue");
        if (!calculate) return CatalogRules.ParseMoney(amountText, "Tax amount");
        var rate = ParseRate(rateText);
        return decimal.Round(revenue * rate / 100m, 2, MidpointRounding.AwayFromZero);
    }
}