using Microsoft.AspNetCore.WebUtilities;

namespace Vendora.Web.Components.UI.Navigation;

/// <summary>Address of the product list. The category and the search are in the address, so a list can be shared and Back works.</summary>
public static class ProductsLink
{
    public const string CategoryParameter = "category";
    public const string SearchParameter = "q";

    public static string For(int? categoryId = null, string? search = null)
    {
        var parameters = new Dictionary<string, string?>();
        if (categoryId is not null) parameters[CategoryParameter] = categoryId.ToString();
        if (!string.IsNullOrWhiteSpace(search)) parameters[SearchParameter] = search.Trim();
        return QueryHelpers.AddQueryString("/products", parameters);
    }
}
