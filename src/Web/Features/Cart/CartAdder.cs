using System.Net;
using Microsoft.JSInterop;
using MudBlazor;
using Vendora.Web.Gateway;
using Vendora.Web.Localization;

namespace Vendora.Web.Features.Cart;

// "Add to cart", the same everywhere: the product flies into the cart icon, the count changes and a message offers the cart.
public sealed class CartAdder(CartState cart, CartUiState cartUi, ISnackbar snackbar, IJSRuntime js)
{
    /// <summary>Gives a photo the ID that <see cref="AddAsync"/> looks for (see ShapePhoto.PhotoId).</summary>
    public static string PhotoId(long productId) => $"product-{productId}";

    /// <returns>False when nothing was added. The customer has already seen the reason.</returns>
    public async Task<bool> AddAsync(long productId, long variantId, string productName, int quantity)
    {
        var result = await cart.AddAsync(variantId, quantity, whenAdded: () => RunScriptAsync("vendoraCart.fly", PhotoId(productId)));
        if (!result.Ok)
        {
            snackbar.Add(Explain(result), Severity.Error);
            return false;
        }

        await RunScriptAsync("vendoraCart.bump");
        snackbar.Add(Text.Format("Added {0} to your cart", productName), Severity.Success, options =>
        {
            options.Action = Text.Get("View cart");
            options.OnClick = _ => cartUi.OpenAsync();
        });
        return true;
    }

    private static string Explain(ApiResult result) => result.Code switch
    {
        // The cart is created by an event after sign-up, so a new account may have to wait a moment.
        "cart_add_item.not_found" => Text.Get("Your cart is still being set up. Try again in a few seconds."),
        "cart.item_unavailable" => Text.Get("This product is no longer for sale."),
        _ when result.Status == HttpStatusCode.NotFound => Text.Get("This product is no longer for sale."),
        _ => result.Error ?? Text.Get("Unable to add this product.")
    };

    // The motion is only decoration: the item is in the cart even when the script fails.
    private async Task RunScriptAsync(string function, params object[] arguments)
    {
        try { await js.InvokeVoidAsync(function, arguments); }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or TaskCanceledException) { }
    }
}
