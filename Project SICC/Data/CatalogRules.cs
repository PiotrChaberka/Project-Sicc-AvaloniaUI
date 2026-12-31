using System;
using System.Globalization;

namespace Project_SICC.Data;

public sealed class CatalogValidationException : Exception
{
    public CatalogValidationException(string message) : base(message) { }
}

public static class CatalogRules
{
    public static decimal ParseMoney(string? input, string label)
    {
        const NumberStyles styles = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign |
                                    NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite;
        if (!decimal.TryParse(input, styles, CultureInfo.InvariantCulture, out var value) &&
            !decimal.TryParse(input, styles, CultureInfo.GetCultureInfo("pl-PL"), out value))
            throw new CatalogValidationException($"{label} must be a valid amount, using a dot or comma.");
        ValidateMoney(value, label);
        return value;
    }

    public static void ValidateMoney(decimal value, string label)
    {
        if (value < 0 || value > 999999999999.99m || decimal.Round(value, 2) != value)
            throw new CatalogValidationException($"{label} must be non-negative with at most two decimal places.");
    }

    public static string Required(string? input, string label, int maxLength)
    {
        var value = input?.Trim() ?? "";
        if (value.Length == 0 || value.Length > maxLength)
            throw new CatalogValidationException($"Enter {label} (maximum {maxLength} characters).");
        return value;
    }
}
