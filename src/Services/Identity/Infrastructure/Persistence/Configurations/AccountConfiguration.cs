namespace Vendora.Services.Identity.Infrastructure.Persistence.Configurations;

public class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        /*
         * Table configuring
         */
        builder.ToTable("accounts");
        builder.HasKey(account => account.Id);
        builder.HasIndex(account => account.Email)
            .IsUnique();

        /*
         * Field configuring
         */
        builder.Property(account => account.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(account => account.Email)
            .HasColumnName("email")
            .HasConversion(email => email.Value, value => EmailAddress.FromTrusted(value))
            .HasMaxLength(EmailAddress.MaxLength)
            .IsRequired();

        builder.Property(account => account.PasswordHash)
            .HasColumnName("password_hash")
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(account => account.Role)
            .HasColumnName("role")
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(account => account.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(account => account.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(account => account.UpdatedAt)
            .HasColumnName("updated_at");

        builder.Property(account => account.EmailVerifiedAt)
            .HasColumnName("email_verified_at");
    }
}
