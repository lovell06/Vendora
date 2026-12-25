namespace Vendora.Services.Inventory.Infrastructure.Persistence.Configurations;

public sealed class InventoryAdjustmentConfiguration : IEntityTypeConfiguration<InventoryAdjustment>
{
    public void Configure(EntityTypeBuilder<InventoryAdjustment> builder)
    {
        builder.ToTable("inventory_adjustments");
        builder.HasKey(adjustment => adjustment.Id);

        builder.Property(adjustment => adjustment.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(adjustment => adjustment.InventoryItemId)
            .HasColumnName("inventory_item_id")
            .IsRequired();

        builder.Property(adjustment => adjustment.QuantityChange)
            .HasColumnName("quantity_change")
            .IsRequired();

        builder.Property(adjustment => adjustment.Reason)
            .HasColumnName("reason")
            .HasMaxLength(InventoryAdjustment.MaxReasonLength)
            .IsRequired();

        builder.Property(adjustment => adjustment.Type)
            .HasColumnName("type")
            .HasConversion<string>()
            .HasMaxLength(16)
            .HasDefaultValue(InventoryAdjustmentType.Manual)
            .IsRequired();

        builder.Property(adjustment => adjustment.OrderId)
            .HasColumnName("order_id");

        builder.Property(adjustment => adjustment.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(adjustment => adjustment.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.HasIndex(adjustment => new
            {
                adjustment.InventoryItemId, 
                adjustment.CreatedAt,
                adjustment.Id
            })
            .IsDescending(false, true, true);

        // An order can change the stock of an item only once per type, even if its event arrives twice.
        builder.HasIndex(adjustment => new
            {
                adjustment.InventoryItemId,
                adjustment.OrderId,
                adjustment.Type
            })
            .IsUnique()
            .HasFilter("order_id IS NOT NULL");
    }
}