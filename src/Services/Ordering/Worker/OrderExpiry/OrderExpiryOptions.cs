namespace Vendora.Services.Ordering.Worker.OrderExpiry;

public sealed class OrderExpiryOptions
{
    public const string SectionName = "OrderExpiry";

    // Placing an order can take 15 seconds after it is saved as Pending: 5 to reserve stock and 10 to save the result.
    public static readonly TimeSpan MinPendingAfter = TimeSpan.FromSeconds(30);

    public TimeSpan PendingAfter { get; init; }
}
