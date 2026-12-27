namespace Vendora.Services.Inventory.Infrastructure.Persistence.Configurations;

public sealed class StockReservationItemConfiguration : IEntityTypeConfiguration<StockReservationItem>
{
    public void Configure(EntityTypeBuilder<StockReservationItem> builder)
    {
        builder.ToTable("stock_reservation_items", table =>
            table.HasCheckConstraint("CK_stock_reservation_items_quantity", "quantity > 0"));

        builder.HasKey(item => new { item.OrderId, item.ProductVariantId });

        builder.Property(item => item.OrderId).HasColumnName("order_id");
        builder.Property(item => item.ProductVariantId).HasColumnName("product_variant_id");
        builder.Property(item => item.Quantity).HasColumnName("quantity");
    }
}
