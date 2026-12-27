namespace Vendora.Services.Inventory.Infrastructure.Persistence.Configurations;

public sealed class StockReservationConfiguration : IEntityTypeConfiguration<StockReservation>
{
    public void Configure(EntityTypeBuilder<StockReservation> builder)
    {
        builder.ToTable("stock_reservations");
        builder.HasKey(reservation => reservation.OrderId);

        builder.Property(reservation => reservation.OrderId)
            .HasColumnName("order_id")
            .ValueGeneratedNever();

        builder.Property(reservation => reservation.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(16);

        builder.Property(reservation => reservation.CreatedAt)
            .HasColumnName("created_at");

        builder.Property(reservation => reservation.UpdatedAt)
            .HasColumnName("updated_at");

        builder.Property(reservation => reservation.Version).IsRowVersion();

        builder.HasMany(reservation => reservation.Items)
            .WithOne()
            .HasForeignKey(item => item.OrderId);
    }
}
