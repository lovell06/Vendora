using MudBlazor;
using Vendora.Web.Gateway;
using Vendora.Web.Gateway.Admin;
using Vendora.Web.Localization;

namespace Vendora.Web.Features.Admin.Products.Shared;

public enum ProductAction { Hide, Show, Discontinue, Reactivate, Delete, Restore }

// Changes the state of a product. Every change can be undone from its message, so none of them asks for confirmation.
public sealed class ProductActions(AdminGatewayClient admin, ISnackbar snackbar)
{
    /// <param name="reload">Reads the product again, after the change and after Undo.</param>
    /// <returns>False when nothing changed. The reason has been shown.</returns>
    public async Task<bool> RunAsync(long productId, string name, ProductAction action, Func<Task> reload)
    {
        var result = await SendAsync(productId, action);
        if (!result.Ok)
        {
            snackbar.Add(result.Error ?? Text.Get("The action failed."), Severity.Error);
            return false;
        }

        await reload();
        snackbar.Add(Text.Format(DoneMessage(action), name), Severity.Success, options =>
        {
            options.VisibleStateDuration = 8000;
            options.Action = Text.Get("Undo");
            options.OnClick = async _ =>
            {
                var undone = await SendAsync(productId, Opposite(action));
                if (undone.Ok) await reload();
                else snackbar.Add(undone.Error ?? Text.Get("The action failed."), Severity.Error);
            };
        });
        return true;
    }

    private Task<ApiResult<NoContent>> SendAsync(long productId, ProductAction action) => action switch
    {
        ProductAction.Hide => admin.HideProductAsync(productId),
        ProductAction.Show => admin.ShowProductAsync(productId),
        ProductAction.Discontinue => admin.DiscontinueProductAsync(productId),
        ProductAction.Reactivate => admin.ReactivateProductAsync(productId),
        ProductAction.Delete => admin.DeleteProductAsync(productId),
        ProductAction.Restore => admin.RestoreProductAsync(productId),
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    private static ProductAction Opposite(ProductAction action) => action switch
    {
        ProductAction.Hide => ProductAction.Show,
        ProductAction.Show => ProductAction.Hide,
        ProductAction.Discontinue => ProductAction.Reactivate,
        ProductAction.Reactivate => ProductAction.Discontinue,
        ProductAction.Delete => ProductAction.Restore,
        ProductAction.Restore => ProductAction.Delete,
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    private static string DoneMessage(ProductAction action) => action switch
    {
        ProductAction.Hide => "{0} is now hidden from the store",
        ProductAction.Show => "{0} is now shown in the store",
        ProductAction.Discontinue => "{0} is no longer for sale",
        ProductAction.Reactivate => "{0} is for sale again",
        ProductAction.Delete => "Deleted {0}",
        ProductAction.Restore => "Restored {0}",
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };
}
