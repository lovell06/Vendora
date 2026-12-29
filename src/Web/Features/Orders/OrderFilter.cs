using Vendora.Web.Localization;

namespace Vendora.Web.Features.Orders;

/// <summary>A filter of the order list. Every status is in exactly one of them, so together they count all orders.</summary>
public sealed record OrderFilter(string Key, string EnglishName, params string[] Statuses)
{
    public static readonly OrderFilter[] Groups =
    [
        new("processing", "In progress", "Pending", "AwaitingPayment", "Confirmed", "Preparing"),
        new("shipping", "On the way", "Delivering"),
        new("delivered", "Delivered", "Completed"),
        new("cancelled", "Cancelled", "Cancelled", "Rejected", "Returned")
    ];

    public string Name => Text.Get(EnglishName);

    /// <summary>Null means all orders, also when the address holds something unknown.</summary>
    public static OrderFilter? Find(string? key) => Groups.FirstOrDefault(group => group.Key == key);
}
