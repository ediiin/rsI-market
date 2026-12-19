using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Market.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderB2BQuote : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "B2BQuoteId",
                table: "Orders",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Orders_B2BQuoteId",
                table: "Orders",
                column: "B2BQuoteId",
                unique: true,
                filter: "[IsDeleted] = 0 AND [B2BQuoteId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_B2BQuotes_B2BQuoteId",
                table: "Orders",
                column: "B2BQuoteId",
                principalTable: "B2BQuotes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Orders_B2BQuotes_B2BQuoteId",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_B2BQuoteId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "B2BQuoteId",
                table: "Orders");
        }
    }
}
