using Vendora.Web.Features.Admin.Products.Shared;

namespace Vendora.Web.Features.Admin.Products.Create;

public sealed class VariantDraft
{
    public string Name { get; set; } = "";
    public string Sku { get; set; } = "";
    public decimal? Price { get; set; }

    /// <summary>The chosen <see cref="ProductPhoto"/> objects.</summary>
    public HashSet<object> Photos { get; } = [];

    public bool IsEmpty => Name.Length == 0 && Sku.Length == 0 && Price is null;
}

// The new-product form model. Scoped to the circuit so a session-expiry redirect to /login and back
// (same tab) does not lose what was typed. Images stay in memory only; nothing is written to storage.
public sealed class ProductDraft
{
    public ProductInfo Info { get; private set; } = new();
    public bool IsVisible { get; set; } = true;
    public List<ProductPhoto> Photos { get; } = [];
    public List<VariantDraft> Variants { get; } = [new()];

    public bool IsDirty => Info.Name.Length > 0 || Info.Brand.Length > 0 || Info.Description.Length > 0 || Photos.Count > 0
        || Variants.Any(variant => !variant.IsEmpty);

    public void RemovePhoto(ProductPhoto photo)
    {
        Photos.Remove(photo);
        foreach (var variant in Variants) variant.Photos.Remove(photo);
    }

    public void Reset()
    {
        Info = new ProductInfo();
        IsVisible = true;
        Photos.Clear();
        Variants.Clear();
        Variants.Add(new VariantDraft());
    }
}
