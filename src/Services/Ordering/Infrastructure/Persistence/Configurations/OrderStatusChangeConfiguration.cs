namespace Vendora.Services.Ordering.Infrastructure.Persistence.Configurations;

public sealed class OrderStatusChangeConfiguration : IEntityTypeConfiguration<OrderStatusChange>
{
    public void Configure(EntityTypeBuilder<OrderStatusChange> builder)
    {
        builder.ToTable("order_status_history");
        builder.HasKey(change => change.Id);
        builder.HasIndex(change => new { change.OrderId, change.OccurredAt });

        builder.Property(change => change.Id)
            .HasColumnName("id");

        builder.Property(change => change.OrderId)
            .HasColumnName("order_id");

        builder.Property(change => change.FromStatus)
            .HasColumnName("from_status")
            .HasConversion<string>()
            .HasMaxLength(16);

        builder.Property(change => change.ToStatus)
            .HasColumnName("to_status")
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(change => change.ActorId)
            .HasColumnName("actor_id");

        builder.Property(change => change.Note)
            .HasColumnName("note")
            .HasMaxLength(OrderStatusChange.MaxNoteLength);

        builder.Property(change => change.OccurredAt)
            .HasColumnName("occurred_at")
            .IsRequired();
    }
}
