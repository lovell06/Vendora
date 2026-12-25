using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vendora.Services.Inventory.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAdjustmentTypeAndOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "created_by",
                table: "inventory_adjustments",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<long>(
                name: "order_id",
                table: "inventory_adjustments",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "type",
                table: "inventory_adjustments",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Manual");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_adjustments_inventory_item_id_order_id_type",
                table: "inventory_adjustments",
                columns: new[] { "inventory_item_id", "order_id", "type" },
                unique: true,
                filter: "order_id IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_inventory_adjustments_inventory_item_id_order_id_type",
                table: "inventory_adjustments");

            migrationBuilder.DropColumn(
                name: "order_id",
                table: "inventory_adjustments");

            migrationBuilder.DropColumn(
                name: "type",
                table: "inventory_adjustments");

            migrationBuilder.AlterColumn<Guid>(
                name: "created_by",
                table: "inventory_adjustments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
