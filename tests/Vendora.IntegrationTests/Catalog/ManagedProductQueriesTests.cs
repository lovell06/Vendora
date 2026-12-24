using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Vendora.IntegrationTests.Infrastructure;
using Vendora.Services.Catalog.Application.Products;
using Vendora.Services.Catalog.Domain.Categories;
using Vendora.Services.Catalog.Domain.Products;
using Vendora.Services.Catalog.Infrastructure.Persistence;
using Vendora.Services.Catalog.Infrastructure.Queries.Products;

namespace Vendora.IntegrationTests.Catalog;

public sealed class ManagedProductQueriesTests(PostgresServer postgres)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 0, 0, 0, TimeSpan.Zero);

    private static readonly IConfiguration Configuration = new ConfigurationBuilder()
        .AddInMemoryCollection([new("AzureBlobStorage:PublicBaseUrl", "http://images/")])
        .Build();

    [Fact]
    public async Task List_returns_the_products_of_each_state()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var context = await CreateContextAsync(ct);
        var phones = await AddCategoryAsync(context, "Phones", ct);
        var laptops = await AddCategoryAsync(context, "Laptops", ct);

        var hidden = NewProduct("Hidden", phones);
        hidden.Hide(Now);
        var discontinued = NewProduct("Discontinued", phones);
        discontinued.Discontinue(Now);
        var deleted = NewProduct("Deleted", phones);
        deleted.Delete(Now);
        // Deleted wins over every other state.
        var deletedAndHidden = NewProduct("Deleted and hidden", phones);
        deletedAndHidden.Hide(Now);
        deletedAndHidden.Delete(Now);
        context.AddRange(
            NewProduct("Visible", phones), hidden, discontinued, deleted, deletedAndHidden, NewProduct("Laptop", laptops));
        await context.SaveChangesAsync(ct);

        await AssertNamesAsync(new(1, 20), null, "Discontinued", "Hidden", "Laptop", "Visible");
        await AssertNamesAsync(new(1, 20), ListManagedProducts.ProductState.Visible, "Discontinued", "Laptop", "Visible");
        await AssertNamesAsync(new(1, 20), ListManagedProducts.ProductState.Hidden, "Hidden");
        await AssertNamesAsync(new(1, 20), ListManagedProducts.ProductState.Discontinued, "Discontinued");
        await AssertNamesAsync(new(1, 20), ListManagedProducts.ProductState.Deleted, "Deleted", "Deleted and hidden");
        await AssertNamesAsync(new(1, 20, CategoryId: laptops), null, "Laptop");
        await AssertNamesAsync(new(1, 20, Search: " HID "), null, "Hidden");

        async Task AssertNamesAsync(
            ListManagedProducts.Query query, ListManagedProducts.ProductState? state, params string[] names)
        {
            var response = await new EfCoreListManagedProductsQueryService(context, Configuration).ExecuteAsync(query, state, ct);

            Assert.Equal(names, response.Products.Select(product => product.Name).Order());
            Assert.Equal(names.Length, response.TotalCount);
        }
    }

    [Fact]
    public async Task Pages_never_repeat_products_created_at_the_same_time()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var context = await CreateContextAsync(ct);
        var category = await AddCategoryAsync(context, "Phones", ct);
        context.AddRange(Enumerable.Range(0, 5).Select(i => NewProduct($"Phone {i}", category)));
        await context.SaveChangesAsync(ct);

        var service = new EfCoreListManagedProductsQueryService(context, Configuration);
        var ids = new List<long>();
        for (var page = 1; page <= 3; page++)
        {
            var response = await service.ExecuteAsync(new(page, 2), null, ct);
            Assert.Equal(5, response.TotalCount);
            ids.AddRange(response.Products.Select(product => product.Id));
        }

        Assert.Equal(await context.Products.Select(p => p.Id).OrderDescending().ToListAsync(ct), ids);
    }

    [Fact]
    public async Task Removed_variants_are_in_the_detail_but_not_in_the_listed_prices()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var context = await CreateContextAsync(ct);
        var product = NewProduct("Phone", await AddCategoryAsync(context, "Phones", ct));
        product.AddVariant(ProductVariant.Create("A", "Black", 100, 0, Now).Value, Now);
        product.AddVariant(ProductVariant.Create("B", "White", 900, 0, Now).Value, Now);
        product.AddImage(ProductImage.Create(0, "products/1.png", "image/png", 1, true, 1, Now).Value, Now);
        product.Variants.Single(variant => variant.Sku == "B").Delete(Now);
        product.Hide(Now);
        product.Delete(Now);
        context.Add(product);
        await context.SaveChangesAsync(ct);

        var detail = await new EfCoreGetManagedProductQueryService(context, Configuration)
            .ExecuteAsync(new(product.Id), ct);

        Assert.NotNull(detail);
        Assert.False(detail.IsVisible);
        Assert.Equal(Now, detail.DeletedAt);
        Assert.Equal("Active", detail.Status);
        Assert.Equal([("A", null), ("B", Now)], detail.Variants.Select(v => (v.Sku, v.DeletedAt)));
        Assert.Equal("http://images/products/1.png", Assert.Single(detail.Images).Url);

        var list = await new EfCoreListManagedProductsQueryService(context, Configuration)
            .ExecuteAsync(new(1, 20), ListManagedProducts.ProductState.Deleted, ct);
        var listed = Assert.Single(list.Products);
        Assert.Equal((100m, 100m, 1), (listed.MinPrice, listed.MaxPrice, listed.VariantCount));
        Assert.Equal("http://images/products/1.png", listed.ImageUrl);
    }

    private async Task<ApplicationDbContext> CreateContextAsync(CancellationToken ct)
    {
        var context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(await postgres.CreateDatabaseAsync(ct))
            .Options);
        await context.Database.MigrateAsync(ct);
        return context;
    }

    private static async Task<int> AddCategoryAsync(ApplicationDbContext context, string name, CancellationToken ct)
    {
        var category = Category.Create(name, Now).Value;
        context.Add(category);
        await context.SaveChangesAsync(ct);
        return category.Id;
    }

    private static Product NewProduct(string name, int categoryId) =>
        Product.Create(name, null, "Acme", categoryId, "VND", true, Now).Value;
}
