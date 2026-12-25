using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Catalog.Application.Products;
using Vendora.Services.Catalog.Domain.Categories;
using Vendora.Services.Catalog.Domain.Products;
using Vendora.Services.Catalog.Infrastructure.Persistence;
using Vendora.Services.Catalog.Infrastructure.Queries.Products;

namespace Vendora.IntegrationTests.Catalog;

// What customers can see and buy, through the public queries.
public sealed class ProductAvailabilityTests(PostgresServer postgres)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 0, 0, 0, TimeSpan.Zero);

    private static readonly IConfiguration Configuration = new ConfigurationBuilder()
        .AddInMemoryCollection([new("AzureBlobStorage:PublicBaseUrl", "http://images/")])
        .Build();

    [Fact]
    public async Task Every_combination_of_states_is_seen_and_sold_correctly()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var context = await CreateContextAsync(ct);
        var categoryId = await AddCategoryAsync(context, ct);

        bool[] both = [true, false];
        var cases = (
            from visible in both
            from active in both
            from productDeleted in both
            from variantDeleted in both
            select (visible, active, productDeleted, variantDeleted,
                product: NewProduct(categoryId, visible, active, productDeleted, variantDeleted, Guid.NewGuid().ToString("N")[..20]))).ToList();
        context.AddRange(cases.Select(c => c.product));
        await context.SaveChangesAsync(ct);

        var listed = (await ListAsync(context, ct)).Rows.Select(row => row.Product.Id).ToHashSet();
        var batch = (await new EfCoreListProductsByIdsQueryService(context)
                .ExecuteAsync(new([.. cases.Select(c => c.product.Variants[0].Id)]), ct))
            .ProductVariants.ToDictionary(variant => variant.VariantId);

        foreach (var (visible, active, productDeleted, variantDeleted, product) in cases)
        {
            var state = $"visible={visible} active={active} productDeleted={productDeleted} variantDeleted={variantDeleted}";
            var variantId = product.Variants[0].Id;
            var canSee = visible && !productDeleted;
            var canBuy = canSee && active && !variantDeleted;

            var detail = await new EfCoreGetProductQueryService(context, Configuration).ExecuteAsync(new(product.Id), ct);
            var variant = await new EfCoreGetVariantQueryService(context).ExecuteAsync(new(variantId), ct);

            Assert.True(canSee == detail is not null, state);
            if (detail is not null)
            {
                Assert.Equal(active ? "Active" : "Discontinued", detail.Status);
                Assert.True(variantDeleted == (detail.Variants.Count == 0), state);
            }

            Assert.True((canSee && !variantDeleted) == listed.Contains(product.Id), state);
            Assert.True(canBuy == variant!.ProductVariant.IsPurchasable, state);
            Assert.True(canBuy == batch[variantId].IsPurchasable, state);
            Assert.Equal("Phone", batch[variantId].ProductName);
        }
    }

    [Fact]
    public async Task Removed_variants_do_not_count_towards_the_prices()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var context = await CreateContextAsync(ct);
        var product = NewProduct(await AddCategoryAsync(context, ct));
        product.AddVariant(ProductVariant.Create("B", "White", 200, 0, Now).Value, Now);
        product.AddVariant(ProductVariant.Create("C", "Gold", 1, 0, Now).Value, Now);
        product.AddVariant(ProductVariant.Create("D", "Red", 900, 0, Now).Value, Now);
        product.Variants.Single(variant => variant.Sku == "C").Delete(Now);
        product.Variants.Single(variant => variant.Sku == "D").Delete(Now);
        context.Add(product);
        await context.SaveChangesAsync(ct);

        var list = await ListAsync(context, ct);
        var detail = await new EfCoreGetProductQueryService(context, Configuration).ExecuteAsync(new(product.Id), ct);

        Assert.Equal(1, list.TotalCount);
        var row = Assert.Single(list.Rows);
        Assert.Equal((100m, 200m), (row.Product.MinPrice, row.Product.MaxPrice));
        Assert.Equal(product.CategoryId, row.Product.CategoryId);
        // Stock of a removed variant must not make the product look in stock.
        Assert.Equal(detail!.Variants.Select(variant => variant.Id).Order(), row.VariantIds.Order());
        Assert.Equal(["A", "B"], detail.Variants.Select(variant => variant.Sku).Order());
    }

    [Fact]
    public async Task Batch_accepts_repeated_ids_but_not_unknown_ones()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var context = await CreateContextAsync(ct);
        var product = NewProduct(await AddCategoryAsync(context, ct));
        context.Add(product);
        await context.SaveChangesAsync(ct);
        var id = product.Variants[0].Id;
        var handler = new ListProductsByIds.Handler(new EfCoreListProductsByIdsQueryService(context));

        var repeated = await handler.Handle(new([id, id]), ct);
        var unknown = await handler.Handle(new([id, id + 1]), ct);

        Assert.Equal(id, Assert.Single(repeated.Value.ProductVariants).VariantId);
        Assert.Equal(ListProductsByIds.Errors.SomeProductsNotFound, unknown.Error);
    }

    private static async Task<ListProducts.ProductPage> ListAsync(ApplicationDbContext context, CancellationToken ct) =>
        (await new EfCoreListProductsQueryService(context, Configuration)
            .ExecuteAsync(new(CategoryId: null, Page: 1, Size: 50, Search: null), ct))!;

    private static Product NewProduct(
        int categoryId,
        bool visible = true,
        bool active = true,
        bool productDeleted = false,
        bool variantDeleted = false,
        string sku = "A")
    {
        var product = Product.Create("Phone", null, "Acme", categoryId, "VND", visible, Now).Value;
        product.AddVariant(ProductVariant.Create(sku, "Black", 100, 0, Now).Value, Now);

        if (!active)
            product.Discontinue(Now);
        if (variantDeleted)
            product.Variants.Single(variant => variant.Sku == sku).Delete(Now);
        if (productDeleted)
            product.Delete(Now);

        return product;
    }

    private async Task<ApplicationDbContext> CreateContextAsync(CancellationToken ct)
    {
        var context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(await postgres.CreateDatabaseAsync(ct))
            .Options);
        await context.Database.MigrateAsync(ct);
        return context;
    }

    private static async Task<int> AddCategoryAsync(ApplicationDbContext context, CancellationToken ct)
    {
        var category = Category.Create("Phones", Now).Value;
        context.Add(category);
        await context.SaveChangesAsync(ct);
        return category.Id;
    }
}
