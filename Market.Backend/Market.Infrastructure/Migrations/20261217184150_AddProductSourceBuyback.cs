using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Market.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddProductSourceBuyback : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Products_Name",
                table: "Products");

            migrationBuilder.AddColumn<int>(
                name: "SourceBuybackRequestId",
                table: "Products",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Products_Name",
                table: "Products",
                column: "Name",
                unique: true,
                filter: "[IsDeleted] = 0 AND [Condition] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Products_SourceBuybackRequestId",
                table: "Products",
                column: "SourceBuybackRequestId",
                unique: true,
                filter: "[IsDeleted] = 0 AND [SourceBuybackRequestId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Products_BuybackRequests_SourceBuybackRequestId",
                table: "Products",
                column: "SourceBuybackRequestId",
                principalTable: "BuybackRequests",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Products_BuybackRequests_SourceBuybackRequestId",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_Name",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_SourceBuybackRequestId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "SourceBuybackRequestId",
                table: "Products");

            migrationBuilder.CreateIndex(
                name: "IX_Products_Name",
                table: "Products",
                column: "Name",
                unique: true,
                filter: "[IsDeleted] = 0");
        }
    }
}
