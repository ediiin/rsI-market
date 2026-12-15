using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Market.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class FixOrderItemDiscountPercent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The old seed stored 5 for 5 %, while orders from the API store the fraction 0.05.
            // A fraction is always below 1 (the biggest discount is 90 %), so only the wrong rows are changed.
            migrationBuilder.Sql("UPDATE OrderItems SET DiscountPercent = DiscountPercent / 100 WHERE DiscountPercent >= 1;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nothing to undo: the fraction is the correct format for the old code too.
        }
    }
}
