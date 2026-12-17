using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Market.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SimplifyBuybackAppraisal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ValidUntilUtc",
                table: "BuybackAppraisals");

            migrationBuilder.RenameColumn(
                name: "OfferedPrice",
                table: "BuybackAppraisals",
                newName: "FinalPrice");

            migrationBuilder.AddColumn<int>(
                name: "PayoutMethod",
                table: "BuybackAppraisals",
                type: "int",
                nullable: false,
                defaultValue: 1); // 1 = cash, for appraisals that already exist

            // The removed status Appraised (5) becomes Completed (8).
            migrationBuilder.Sql("UPDATE BuybackRequests SET Status = 8 WHERE Status = 5;");
            migrationBuilder.Sql("UPDATE BuybackStatusHistories SET Status = 8 WHERE Status = 5;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PayoutMethod",
                table: "BuybackAppraisals");

            migrationBuilder.RenameColumn(
                name: "FinalPrice",
                table: "BuybackAppraisals",
                newName: "OfferedPrice");

            migrationBuilder.AddColumn<DateTime>(
                name: "ValidUntilUtc",
                table: "BuybackAppraisals",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));
        }
    }
}
