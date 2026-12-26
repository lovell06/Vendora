using System.Globalization;

namespace Vendora.Web.Gateway;

public static class PriceFormatter
{
    private static readonly CultureInfo Vietnamese = new("vi-VN");

    // The space before the currency sign does not break, so the sign never ends up alone on a line.
    public static string Format(decimal amount, string currency) =>
        string.Equals(currency, "VND", StringComparison.OrdinalIgnoreCase)
            ? string.Create(Vietnamese, $"{amount:N0}\u00a0₫")
            : string.Create(CultureInfo.InvariantCulture, $"{amount:N2} {currency.ToUpperInvariant()}");

    /// <summary>One price, or "From {lowest}" when the options of a product have different prices.</summary>
    public static string FormatFrom(decimal min, decimal max, string currency) =>
        min == max ? Format(min, currency) : Localization.Text.Format("From {0}", Format(min, currency));

    public static string FormatRange(decimal min, decimal max, string currency) =>
        min == max ? Format(min, currency) : $"{Format(min, currency)} – {Format(max, currency)}";
}
