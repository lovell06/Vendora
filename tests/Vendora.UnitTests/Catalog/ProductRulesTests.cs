using Vendora.BuildingBlocks.Results;
using Vendora.Services.Catalog.Domain.Products;

namespace Vendora.UnitTests.Catalog;

public sealed class ProductRulesTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("0.001")]
    public void Variant_price_must_be_positive(string raw)
    {
        var price = decimal.Parse(raw, System.Globalization.CultureInfo.InvariantCulture);
        var variant = ProductVariant.Create("SKU-1", "Black", 100, 0, Now).Value;

        var created = ProductVariant.Create("SKU-1", "Black", price, 0, Now);
        var changed = variant.ChangePrice(price, Now);

        Assert.Equal("product_variant.price_must_be_positive", created.Error.Code);
        Assert.Equal("product_variant.price_must_be_positive", changed.Error.Code);
        Assert.Equal(ErrorType.Validation, changed.Error.Type);
        Assert.Equal(100, variant.Price);
    }

    [Theory]
    [InlineData("USD")]
    [InlineData("vnd")]
    [InlineData("")]
    public void Product_currency_must_be_vnd(string currency)
    {
        var result = Product.Create("Phone", null, "Acme", 1, currency, true, Now);

        Assert.Equal("product.currency_not_supported", result.Error.Code);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    [Fact]
    public void Changes_follow_the_same_rules_as_creation()
    {
        var product = NewProduct();

        Assert.Equal(Errors.ProductNameIsNull, product.Rename("  ", Now).Error);
        Assert.Equal(Errors.ProductBrandIsNull, product.ChangeBrand("  ", Now).Error);
        Assert.Equal(Errors.InvalidProductCategory, product.ChangeCategory(-1, Now).Error);

        Assert.Equal("Phone", product.Name);
        Assert.Equal("Acme", product.Brand);
        Assert.Equal(1, product.CategoryId);
        Assert.Null(product.UpdatedAt);
    }

    [Fact]
    public void Changes_are_trimmed()
    {
        var product = NewProduct();

        product.Rename(" Tablet ", Now);
        product.ChangeBrand(" Other ", Now);
        product.ChangeDescription(" Text ", Now);

        Assert.Equal("Tablet", product.Name);
        Assert.Equal("Other", product.Brand);
        Assert.Equal("Text", product.Description);
    }

    private static Product NewProduct() => Product.Create("Phone", null, "Acme", 1, "VND", true, Now).Value;
}
