using System.Globalization;
using Microsoft.AspNetCore.WebUtilities;

namespace Vendora.Web.Features.Orders;

/// <summary>Addresses of the order pages, and the number of an order as customers see it.</summary>
public static class OrderLink
{
    public const string FilterParameter = "status";
    public const string PageParameter = "page";
    public const string ItemsParameter = "items";

    public static string Number(long orderId) => string.Create(CultureInfo.InvariantCulture, $"VD-{orderId}");

    public static string Details(long orderId) => $"/orders/{orderId}";

    public static string Placed(long orderId) => $"/orders/{orderId}/success";

    /// <summary>The chosen products are in the address, so a reload buys the same products.</summary>
    public static string Checkout(IEnumerable<long> variantIds) =>
        QueryHelpers.AddQueryString("/checkout", variantIds.Select(id => KeyValuePair.Create(ItemsParameter, (string?)id.ToString(CultureInfo.InvariantCulture))));

    public static string List(string? filter = null, int page = 1)
    {
        var parameters = new Dictionary<string, string?>();
        if (!string.IsNullOrEmpty(filter)) parameters[FilterParameter] = filter;
        if (page > 1) parameters[PageParameter] = page.ToString(CultureInfo.InvariantCulture);
        return QueryHelpers.AddQueryString("/orders", parameters);
    }
}
