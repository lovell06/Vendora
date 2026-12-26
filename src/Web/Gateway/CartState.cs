namespace Vendora.Web.Gateway;

public sealed record CartLine(
    long VariantId, long? ProductId, string ProductName, string? VariantName, int Quantity,
    decimal? UnitPrice, string? Currency)
{
    // False when the variant or its product is hidden, discontinued or deleted.
    public bool IsForSale { get; init; } = true;

    // The next three come from the product itself and are null until it is loaded.
    public int? AvailableQuantity { get; init; }
    public int? CategoryId { get; init; }
    public ProductImageDto? Image { get; init; }

    public bool HasPrice => UnitPrice is not null && Currency is not null;
    public bool IsOutOfStock => AvailableQuantity <= 0;

    // Only these lines can be selected and counted. The others stay in the cart until the customer removes them.
    public bool CanBuy => HasPrice && IsForSale && !IsOutOfStock;
    public decimal LineTotal => (UnitPrice ?? 0m) * Quantity;
    public string UnitPriceText => HasPrice ? PriceFormatter.Format(UnitPrice!.Value, Currency!) : "";
    public string PriceText => HasPrice ? PriceFormatter.Format(LineTotal, Currency!) : "";
}

// Cart of the signed-in user for this circuit; the backend cart is the source of truth.
// Selection ("which lines to buy") is client-side state: the order API takes the chosen variant ids.
public sealed class CartState(GatewayClient gateway, UserSession session)
{
    private const int QuantityDebounceMs = 400;

    private readonly HashSet<long> _selected = [];
    private readonly HashSet<long> _known = [];
    private readonly HashSet<long> _busy = [];
    private readonly Dictionary<long, CancellationTokenSource> _pending = [];
    private readonly Dictionary<long, ProductDetailDto> _products = []; // photos and stock, kept for the next time the cart opens
    private int _refreshVersion;
    private bool _refreshingProducts;

    public IReadOnlyList<CartLine> Lines { get; private set; } = [];
    public int Count => Lines.Sum(line => line.Quantity);
    public bool Loading { get; private set; }
    public string? Error { get; private set; }
    public bool PlacingOrder { get; private set; }
    public event Action? Changed;

    // Raised when a background change (quantity, remove) failed and was rolled back.
    public event Action<string>? OperationFailed;

    // ---- Selection ----

    public IReadOnlyList<CartLine> SelectedLines => Lines.Where(line => _selected.Contains(line.VariantId)).ToList();
    public int SelectedCount => SelectedLines.Count;
    public int SelectedQuantity => SelectedLines.Sum(line => line.Quantity);
    public decimal SelectedTotal => SelectedLines.Sum(line => line.LineTotal);
    public bool HasMixedCurrency => SelectedLines.Select(line => line.Currency).Distinct().Count() > 1;
    public string? SelectedCurrency => SelectedLines.Select(line => line.Currency).FirstOrDefault();
    public bool AllSelected => Lines.Any(line => line.CanBuy) && Lines.Where(line => line.CanBuy).All(line => _selected.Contains(line.VariantId));
    public bool SomeSelected => _selected.Count > 0 && !AllSelected;
    public bool IsSelected(long variantId) => _selected.Contains(variantId);
    public bool IsBusy(long variantId) => _busy.Contains(variantId);
    public bool IsAnyBusy => _busy.Count > 0 || PlacingOrder;

    public void SetSelected(long variantId, bool selected)
    {
        var line = Lines.FirstOrDefault(l => l.VariantId == variantId);
        if (line is null || !line.CanBuy) return;
        if (selected) _selected.Add(variantId); else _selected.Remove(variantId);
        Changed?.Invoke();
    }

    public void SelectAll(bool selected)
    {
        _selected.Clear();
        if (selected) foreach (var line in Lines.Where(l => l.CanBuy)) _selected.Add(line.VariantId);
        Changed?.Invoke();
    }

    // ---- Loading ----

    // Photos and stock need one more request for each product, so only an open cart asks for them (withProducts).
    public async Task RefreshAsync(bool withProducts = false)
    {
        await session.EnsureLoadedAsync();
        if (!session.IsAuthenticated) { Clear(); return; }

        // A refresh replaces the one that is still running, so it also takes over that one's products.
        withProducts |= Loading && _refreshingProducts;
        _refreshingProducts = withProducts;
        var version = ++_refreshVersion;
        Loading = true;
        Changed?.Invoke();
        try
        {
            var cart = await gateway.GetCartAsync();
            if (version != _refreshVersion) return; // A newer refresh superseded this one.
            if (cart.NotFound) { ApplyLines([]); Error = null; return; } // Cart not initialized yet = empty.
            if (!cart.Ok || cart.Value is null) { Error = cart.Error; return; }

            var items = cart.Value.Items;
            if (items.Count == 0) { ApplyLines([]); Error = null; return; }

            var lookup = await gateway.LookupVariantsAsync(items.Select(item => item.ProductVariantId));
            if (version != _refreshVersion) return;
            var variants = lookup.Ok && lookup.Value is not null
                ? lookup.Value.ProductVariants.ToDictionary(variant => variant.VariantId)
                : [];

            Error = null;
            ApplyLines(items.Select(item => ToLine(item, variants.GetValueOrDefault(item.ProductVariantId))).ToList());

            if (!withProducts || variants.Count == 0) return;
            Changed?.Invoke();
            await LoadProductsAsync(variants.Values.Select(variant => variant.ProductId).Distinct());
            if (version != _refreshVersion) return;
            ApplyLines(Lines.Select(AddProduct).ToList());
        }
        finally
        {
            if (version == _refreshVersion) Loading = false;
            Changed?.Invoke();
        }
    }

    private CartLine ToLine(CartItemDto item, VariantLookupDto? variant) => variant is null
        ? new CartLine(item.ProductVariantId, null, $"Item #{item.ProductVariantId}", null, item.Quantity, null, null)
        : AddProduct(new CartLine(item.ProductVariantId, variant.ProductId, variant.ProductName, variant.VariantName,
            item.Quantity, variant.Price, variant.Currency) { IsForSale = variant.IsPurchasable });

    private CartLine AddProduct(CartLine line)
    {
        if (line.ProductId is not { } productId || !_products.TryGetValue(productId, out var product)) return line;
        var variant = product.Variants.FirstOrDefault(v => v.Id == line.VariantId);
        return line with
        {
            CategoryId = product.Category.Id,
            Image = product.ImageOf(variant),
            AvailableQuantity = variant?.AvailableQuantity
        };
    }

    // A product that cannot be loaded (hidden, deleted, or Catalog is down) leaves its line without a photo; the line stays usable.
    private async Task LoadProductsAsync(IEnumerable<long> productIds)
    {
        var results = await Task.WhenAll(productIds.Select(async id => (Id: id, Result: await gateway.GetProductAsync(id))));
        foreach (var (id, result) in results)
        {
            if (result.Ok && result.Value is not null) _products[id] = result.Value;
            else _products.Remove(id);
        }
    }

    // Keeps the selection in step with the lines: new lines start selected, lines that are gone or cannot be bought drop out.
    private void ApplyLines(IReadOnlyList<CartLine> lines)
    {
        Lines = lines;
        var buyable = lines.Where(l => l.CanBuy).Select(l => l.VariantId).ToHashSet();
        var ids = lines.Select(l => l.VariantId).ToHashSet();
        _selected.RemoveWhere(id => !buyable.Contains(id));
        foreach (var line in lines)
            if (_known.Add(line.VariantId) && line.CanBuy) _selected.Add(line.VariantId);
        _known.IntersectWith(ids);
        _busy.RemoveWhere(id => !ids.Contains(id));
    }

    // ---- Changes ----

    /// <param name="whenAdded">Runs after the server accepted the item and before the new count is shown.</param>
    public async Task<ApiResult<NoContent>> AddAsync(long variantId, int quantity, Func<Task>? whenAdded = null)
    {
        var result = await gateway.AddToCartAsync(variantId, quantity);
        if (!result.Ok) return result;
        if (whenAdded is not null) await whenAdded();
        await RefreshAsync();
        return result;
    }

    // Optimistic: the line and the totals change at once; the request is sent after a short pause so that
    // pressing "+" several times costs one request. A failure rolls back to the server state.
    public void ChangeQuantity(long variantId, int quantity)
    {
        var line = Lines.FirstOrDefault(l => l.VariantId == variantId);
        if (line is null || quantity < 1 || line.Quantity == quantity) return;

        Lines = Lines.Select(l => l.VariantId == variantId ? l with { Quantity = quantity } : l).ToList();
        if (_pending.Remove(variantId, out var previous)) previous.Cancel();
        var source = new CancellationTokenSource();
        _pending[variantId] = source;
        _busy.Add(variantId);
        Changed?.Invoke();
        _ = CommitQuantityAsync(variantId, quantity, source);
    }

    private async Task CommitQuantityAsync(long variantId, int quantity, CancellationTokenSource source)
    {
        try { await Task.Delay(QuantityDebounceMs, source.Token); }
        catch (OperationCanceledException) { return; }

        var result = await gateway.SetCartQuantityAsync(variantId, quantity);
        if (!_pending.TryGetValue(variantId, out var current) || current != source) return; // Changed again meanwhile.

        _pending.Remove(variantId);
        _busy.Remove(variantId);
        if (result.Ok) { Changed?.Invoke(); return; }

        OperationFailed?.Invoke(result.Error ?? Vendora.Web.Localization.Text.Get("Unable to update your cart."));
        await RefreshAsync();
    }

    // Removes lines at once in the UI. Returns the lines that were removed so the caller can offer "Undo".
    public async Task<IReadOnlyList<CartLine>> RemoveLinesAsync(IEnumerable<long> variantIds)
    {
        var ids = variantIds.ToHashSet();
        var removed = Lines.Where(l => ids.Contains(l.VariantId)).ToList();
        if (removed.Count == 0) return [];

        foreach (var id in ids) if (_pending.Remove(id, out var source)) source.Cancel();
        Lines = Lines.Where(l => !ids.Contains(l.VariantId)).ToList();
        foreach (var id in ids) { _selected.Remove(id); _known.Remove(id); _busy.Remove(id); }
        Changed?.Invoke();

        var results = await Task.WhenAll(ids.Select(id => gateway.RemoveFromCartAsync(id)));
        var failed = results.FirstOrDefault(r => !r.Ok);
        if (failed is not null)
        {
            OperationFailed?.Invoke(failed.Error ?? Vendora.Web.Localization.Text.Get("Unable to update your cart."));
            await RefreshAsync();
            return [];
        }
        return removed;
    }

    // Places an order for the selected lines. The backend removes ordered items from the cart through an
    // event, so they are dropped locally first and the cart is read again a little later.
    public async Task<ApiResult<NoContent>> CheckoutAsync()
    {
        var chosen = SelectedLines;
        if (chosen.Count == 0 || PlacingOrder)
            return ApiResult<NoContent>.Fail(Vendora.Web.Localization.Text.Get("Select at least one item to check out."), System.Net.HttpStatusCode.BadRequest);

        PlacingOrder = true;
        Changed?.Invoke();
        try
        {
            var result = await gateway.PlaceOrderAsync(chosen.Select(l => l.VariantId));
            if (result.Ok)
            {
                var ids = chosen.Select(l => l.VariantId).ToHashSet();
                Lines = Lines.Where(l => !ids.Contains(l.VariantId)).ToList();
                foreach (var id in ids) { _selected.Remove(id); _known.Remove(id); }
                _ = RefreshLaterAsync();
            }
            return result;
        }
        finally
        {
            PlacingOrder = false;
            Changed?.Invoke();
        }
    }

    private async Task RefreshLaterAsync()
    {
        await Task.Delay(2000);
        try { await RefreshAsync(); } catch (Exception) { /* The circuit may be gone. */ }
    }

    public void Clear()
    {
        foreach (var source in _pending.Values) source.Cancel();
        _pending.Clear();
        _selected.Clear();
        _known.Clear();
        _busy.Clear();
        _products.Clear();
        Lines = [];
        Error = null;
        Loading = false;
        Changed?.Invoke();
    }
}
