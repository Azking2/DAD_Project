using Microsoft.EntityFrameworkCore.Migrations;

namespace ListLink.Desktop.Data.Migrations;

public partial class ListerPlansAndCorrections : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("RequestedPaymentPlan", "Transactions", type: "TEXT", nullable: true);
        migrationBuilder.AddColumn<decimal>("RequestedCashAmount", "Transactions", type: "TEXT", nullable: true);
        migrationBuilder.AddColumn<long>("TransactionItemId", "Corrections", type: "INTEGER", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("TransactionItemId", "Corrections");
        migrationBuilder.DropColumn("RequestedCashAmount", "Transactions");
        migrationBuilder.DropColumn("RequestedPaymentPlan", "Transactions");
    }
}
