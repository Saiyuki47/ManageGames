using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ManageGames.Migrations
{
    /// <inheritdoc />
    public partial class RenameWishlistColumn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "IsOnWishList",
                table: "Games",
                newName: "IsOnWishlist");

            migrationBuilder.RenameIndex(
                name: "IX_Games_UserId_IsOnWishList",
                table: "Games",
                newName: "IX_Games_UserId_IsOnWishlist");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "IsOnWishlist",
                table: "Games",
                newName: "IsOnWishList");

            migrationBuilder.RenameIndex(
                name: "IX_Games_UserId_IsOnWishlist",
                table: "Games",
                newName: "IX_Games_UserId_IsOnWishList");
        }
    }
}
