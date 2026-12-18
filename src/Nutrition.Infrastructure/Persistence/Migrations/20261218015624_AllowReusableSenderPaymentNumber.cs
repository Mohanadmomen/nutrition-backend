using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nutrition.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AllowReusableSenderPaymentNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_ManualPayments_ReferenceNumber",
                table: "ManualPayments");

            migrationBuilder.CreateIndex(
                name: "IX_ManualPayments_ReferenceNumber",
                table: "ManualPayments",
                column: "ReferenceNumber");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ManualPayments_ReferenceNumber",
                table: "ManualPayments");

            migrationBuilder.CreateIndex(
                name: "UX_ManualPayments_ReferenceNumber",
                table: "ManualPayments",
                column: "ReferenceNumber",
                unique: true,
                filter: "[ReferenceNumber] IS NOT NULL AND [ReviewStatus] IN (0, 1)");
        }
    }
}
