namespace Vendora.Services.Identity.Infrastructure.Persistence.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        /*
         * Table configuring
         */
        builder.ToTable("users");
        builder.HasKey(user => user.Id);
        builder.HasOne<Account>()
            .WithOne()
            .HasForeignKey<User>(user => user.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(user => user.Addresses)
            .WithOne()
            .HasForeignKey(address => address.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        /*
         * Field configuring
         */
        builder.Property(user => user.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(user => user.FullName)
            .HasColumnName("full_name")
            .HasMaxLength(User.MaxFullNameLength)
            .IsRequired();

        builder.Property(user => user.PhoneNumber)
            .HasColumnName("phone_number")
            .HasConversion(phoneNumber => phoneNumber.Value, value => PhoneNumber.FromTrusted(value))
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(user => user.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(user => user.UpdatedAt)
            .HasColumnName("updated_at");
    }
}
