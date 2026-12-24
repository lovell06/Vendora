using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vendora.Services.Cart.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCartVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "carts",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "xmin",
                table: "carts");
        }
    }
}
