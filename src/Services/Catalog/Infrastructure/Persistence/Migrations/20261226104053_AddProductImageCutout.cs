using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vendora.Services.Catalog.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProductImageCutout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "cutout_object_key",
                table: "product_images",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "cutout_size_bytes",
                table: "product_images",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "use_cutout",
                table: "product_images",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddCheckConstraint(
                name: "ck_product_images_cutout",
                table: "product_images",
                sql: "(cutout_object_key IS NULL) = (cutout_size_bytes IS NULL) AND (NOT use_cutout OR cutout_object_key IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_product_images_cutout",
                table: "product_images");

            migrationBuilder.DropColumn(
                name: "cutout_object_key",
                table: "product_images");

            migrationBuilder.DropColumn(
                name: "cutout_size_bytes",
                table: "product_images");

            migrationBuilder.DropColumn(
                name: "use_cutout",
                table: "product_images");
        }
    }
}
