namespace Vendora.Services.Catalog.Infrastructure.Persistence.Configurations;

public class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> builder)
    {
        builder.ToTable("product_images", table => table.HasCheckConstraint(
            "ck_product_images_cutout",
            "(cutout_object_key IS NULL) = (cutout_size_bytes IS NULL) "
            + "AND (NOT use_cutout OR cutout_object_key IS NOT NULL)"));
        builder.HasKey(image => image.Id);
        builder.HasIndex(image => new { image.ProductId, image.SortOrder }).IsUnique();
        builder.HasIndex(image => image.ProductId)
            .HasDatabaseName("ux_product_images_primary")
            .IsUnique()
            .HasFilter("is_primary = TRUE");
        
        builder.Property(image => image.Id)
            .HasColumnName("id");

        builder.Property(image => image.ProductId)
            .HasColumnName("product_id")
            .IsRequired();

        builder.Property(image => image.ObjectKey)
            .HasColumnName("object_key")
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(image => image.ContentType)
            .HasColumnName("content_type")
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(image => image.SizeBytes)
            .HasColumnName("size_bytes")
            .IsRequired();

        builder.Property(image => image.IsPrimary)
            .HasColumnName("is_primary")
            .IsRequired();

        builder.Property(image => image.SortOrder)
            .HasColumnName("sort_order")
            .IsRequired();

        builder.Property(image => image.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(image => image.CutoutObjectKey)
            .HasColumnName("cutout_object_key")
            .HasMaxLength(256);

        builder.Property(image => image.CutoutSizeBytes)
            .HasColumnName("cutout_size_bytes");

        builder.Property(image => image.UseCutout)
            .HasColumnName("use_cutout")
            .HasDefaultValue(false)
            .IsRequired();
    }
}