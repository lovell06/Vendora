namespace Vendora.Services.Identity.Infrastructure.Persistence.Configurations;

public class UserAddressConfiguration : IEntityTypeConfiguration<UserAddress>
{
    public void Configure(EntityTypeBuilder<UserAddress> builder)
    {
        /*
         * Table configuring
         */
        builder.ToTable("user_addresses");
        builder.HasKey(address => address.Id);
        builder.HasIndex(address => address.UserId, "ix_user_addresses_user_id");
        builder.HasIndex(address => address.UserId, "ux_user_addresses_default")
            .IsUnique()
            .HasFilter("is_default AND deleted_at IS NULL");

        /*
         * Field configuring
         */
        builder.Property(address => address.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(address => address.UserId)
            .HasColumnName("user_id")
            .IsRequired();

        builder.ComplexProperty(address => address.Details, details =>
        {
            details.Property(d => d.RecipientName)
                .HasColumnName("recipient_name")
                .HasMaxLength(AddressDetails.MaxRecipientNameLength)
                .IsRequired();

            details.Property(d => d.PhoneNumber)
                .HasColumnName("phone_number")
                .HasConversion(phoneNumber => phoneNumber.Value, value => PhoneNumber.FromTrusted(value))
                .HasMaxLength(20)
                .IsRequired();

            details.Property(d => d.Province)
                .HasColumnName("province")
                .HasMaxLength(AddressDetails.MaxPlaceNameLength)
                .IsRequired();

            details.Property(d => d.District)
                .HasColumnName("district")
                .HasMaxLength(AddressDetails.MaxPlaceNameLength);

            details.Property(d => d.Ward)
                .HasColumnName("ward")
                .HasMaxLength(AddressDetails.MaxPlaceNameLength)
                .IsRequired();

            details.Property(d => d.Street)
                .HasColumnName("street")
                .HasMaxLength(AddressDetails.MaxStreetLength)
                .IsRequired();

            details.Property(d => d.Note)
                .HasColumnName("note")
                .HasMaxLength(AddressDetails.MaxNoteLength);
        });

        builder.Property(address => address.IsDefault)
            .HasColumnName("is_default")
            .IsRequired();

        builder.Property(address => address.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(address => address.UpdatedAt)
            .HasColumnName("updated_at");

        builder.Property(address => address.DeletedAt)
            .HasColumnName("deleted_at");
    }
}
