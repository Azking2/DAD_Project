using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ListLink.Desktop.Data.Migrations
{
    /// <inheritdoc />
    public partial class CashierPaymentDecision : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CashierDecision",
                table: "Transactions",
                type: "TEXT",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequestedPaymentType",
                table: "Transactions",
                type: "TEXT",
                maxLength: 16,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CashierDecision",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "RequestedPaymentType",
                table: "Transactions");
        }
    }
}
