namespace Vendora.Services.Cart.Domain.Carts;

public class Cart
{
    public long Id { get; init; }
    public Guid UserId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? UpdatedAt { get; private set; }
    // Only checked when the row of the cart itself is saved, so changes to items must also set UpdatedAt.
    public uint Version { get; init; }
    private readonly List<CartItem> _items = [];
    public IReadOnlyList<CartItem> Items => _items;

    private Cart()
    {
    }

    public static Cart Create(Guid userId, DateTimeOffset createdAt)
    {
        return new Cart
        {
            Id = 0,
            UserId = userId,
            CreatedAt = createdAt
        };
    }

    // Adds to the quantity when the variant is already in the cart.
    public Result AddItem(long productVariantId, int quantity, DateTimeOffset updatedAt)
    {
        var item = _items.SingleOrDefault(i => i.ProductVariantId == productVariantId);

        if (item is not null)
        {
            var increaseResult = item.IncreaseQuantity(quantity, updatedAt);
            if (increaseResult.IsFailure)
                return increaseResult;
        }
        else
        {
            var createResult = CartItem.Create(productVariantId, quantity, updatedAt);
            if (createResult.IsFailure)
                return Result.Failure(createResult.Error);

            _items.Add(createResult.Value);
        }

        UpdatedAt = updatedAt;

        return Result.Success();
    }

    public void RemoveItem(CartItem item, DateTimeOffset updatedAt)
    {
        _items.Remove(item);
        UpdatedAt = updatedAt;
    }

    public void RemoveItems(IReadOnlyList<long> productVariantIds, DateTimeOffset deletedAt)
    {
        var productVariantIdsHashSet = productVariantIds.ToHashSet();

        var removeCount = _items.RemoveAll(item => productVariantIdsHashSet.Contains(item.ProductVariantId));

        if (removeCount > 0)
            UpdatedAt = deletedAt;
    }

    public Result SetItemQuantity(
        long productVariantId, 
        int quantity,
        DateTimeOffset updatedAt)
    {
        var item = _items.SingleOrDefault(i => i.ProductVariantId == productVariantId);

        return item is not null
            ? item.SetQuantity(quantity, updatedAt)
            : Result.Failure(CartErrors.ProductNotExistsInCart);
    }
}