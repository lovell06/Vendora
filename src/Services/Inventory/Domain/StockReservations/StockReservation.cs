namespace Vendora.Services.Inventory.Domain.StockReservations;

public sealed class StockReservation
{
    public long OrderId { get; }
    public StockReservationStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; }
    public DateTimeOffset? UpdatedAt { get; private set; }
    public uint Version { get; init; }

    private readonly List<StockReservationItem> _items = [];
    public IReadOnlyList<StockReservationItem> Items => _items;

    private StockReservation(long orderId, StockReservationStatus status, DateTimeOffset createdAt)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(orderId);

        OrderId = orderId;
        Status = status;
        CreatedAt = createdAt;
    }

    public static StockReservation Create(
        long orderId, IReadOnlyDictionary<long, int> quantities, DateTimeOffset createdAt)
    {
        ArgumentOutOfRangeException.ThrowIfZero(quantities.Count);

        var reservation = new StockReservation(orderId, StockReservationStatus.Active, createdAt);
        foreach (var (variantId, quantity) in quantities)
            reservation._items.Add(new StockReservationItem(orderId, variantId, quantity));

        return reservation;
    }

    public static StockReservation CreateReleased(long orderId, DateTimeOffset createdAt) =>
        new(orderId, StockReservationStatus.Released, createdAt);

    public bool HasSameItems(IReadOnlyDictionary<long, int> quantities) =>
        Items.Count == quantities.Count &&
        Items.All(item => quantities.TryGetValue(item.ProductVariantId, out var quantity) && item.Quantity == quantity);

    public bool TryRelease(DateTimeOffset releasedAt)
    {
        if (Status != StockReservationStatus.Active)
            return false;

        Status = StockReservationStatus.Released;
        UpdatedAt = releasedAt;
        return true;
    }
}
