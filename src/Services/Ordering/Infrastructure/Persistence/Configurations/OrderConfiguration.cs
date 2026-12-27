namespace Vendora.Services.Ordering.Infrastructure.Persistence.Configurations;

public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");
        builder.HasKey(o => o.Id);

        // A repeated request with the same key finds its order instead of placing another one.
        builder.HasIndex(o => new { o.UserId, o.IdempotencyKey }).IsUnique();
        builder.HasIndex(o => new { o.UserId, o.CreatedAt, o.Id });
        builder.HasIndex(o => new { o.Status, o.CreatedAt });

        builder.Property(o => o.Id)
            .HasColumnName("id");

        builder.Property(o => o.UserId)
            .HasColumnName("user_id")
            .IsRequired();

        builder.Property(o => o.IdempotencyKey)
            .HasColumnName("idempotency_key")
            .HasMaxLength(Order.MaxIdempotencyKeyLength)
            .IsRequired();

        builder.Property(o => o.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(o => o.CustomerEmail)
            .HasColumnName("customer_email")
            .HasMaxLength(Order.MaxCustomerEmailLength);

        builder.ComplexProperty(o => o.ShippingAddress, address =>
        {
            address.Property(a => a.RecipientName)
                .HasColumnName("shipping_recipient_name")
                .HasMaxLength(ShippingAddress.MaxRecipientNameLength)
                .IsRequired();

            address.Property(a => a.PhoneNumber)
                .HasColumnName("shipping_phone_number")
                .HasMaxLength(ShippingAddress.MaxPhoneNumberLength)
                .IsRequired();

            address.Property(a => a.Province)
                .HasColumnName("shipping_province")
                .HasMaxLength(ShippingAddress.MaxPlaceNameLength)
                .IsRequired();

            address.Property(a => a.District)
                .HasColumnName("shipping_district")
                .HasMaxLength(ShippingAddress.MaxPlaceNameLength);

            address.Property(a => a.Ward)
                .HasColumnName("shipping_ward")
                .HasMaxLength(ShippingAddress.MaxPlaceNameLength)
                .IsRequired();

            address.Property(a => a.Street)
                .HasColumnName("shipping_street")
                .HasMaxLength(ShippingAddress.MaxStreetLength)
                .IsRequired();

            address.Property(a => a.Note)
                .HasColumnName("shipping_note")
                .HasMaxLength(ShippingAddress.MaxNoteLength);
        });

        builder.Property(o => o.Subtotal)
            .HasColumnName("subtotal")
            .IsRequired();

        builder.Property(o => o.ShippingFee)
            .HasColumnName("shipping_fee")
            .IsRequired();

        builder.Property(o => o.Total)
            .HasColumnName("total")
            .IsRequired();

        builder.Property(o => o.PaymentMethod)
            .HasColumnName("payment_method")
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(o => o.PaymentStatus)
            .HasColumnName("payment_status")
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(o => o.PaymentExpiresAt)
            .HasColumnName("payment_expires_at");

        builder.Property(o => o.Carrier)
            .HasColumnName("carrier")
            .HasMaxLength(Order.MaxCarrierLength);

        builder.Property(o => o.TrackingCode)
            .HasColumnName("tracking_code")
            .HasMaxLength(Order.MaxTrackingCodeLength);

        builder.Property(o => o.CancelReason)
            .HasColumnName("cancel_reason")
            .HasMaxLength(Order.MaxCancelReasonLength);

        builder.Property(o => o.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(o => o.UpdatedAt)
            .HasColumnName("updated_at")
            .IsRequired(false);

        builder.Property(o => o.PaidAt)
            .HasColumnName("paid_at")
            .IsRequired(false);

        builder.Property(o => o.Currency)
            .HasColumnName("currency")
            .HasMaxLength(3)
            .IsRequired();

        builder.Property(order => order.Version).IsRowVersion();

        builder.HasMany(o => o.Items)
            .WithOne()
            .HasForeignKey(i => i.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(o => o.StatusHistory)
            .WithOne()
            .HasForeignKey(change => change.OrderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}