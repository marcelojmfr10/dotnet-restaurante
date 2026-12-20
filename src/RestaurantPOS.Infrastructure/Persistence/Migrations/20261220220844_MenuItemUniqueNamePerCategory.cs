using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RestaurantPOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MenuItemUniqueNamePerCategory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_menu_items_MenuCategoryId",
                table: "menu_items");

            migrationBuilder.CreateIndex(
                name: "IX_menu_items_MenuCategoryId_Name",
                table: "menu_items",
                columns: new[] { "MenuCategoryId", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_menu_items_MenuCategoryId_Name",
                table: "menu_items");

            migrationBuilder.CreateIndex(
                name: "IX_menu_items_MenuCategoryId",
                table: "menu_items",
                column: "MenuCategoryId");
        }
    }
}
