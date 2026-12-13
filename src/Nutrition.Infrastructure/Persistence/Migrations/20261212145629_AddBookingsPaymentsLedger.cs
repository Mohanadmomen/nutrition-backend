using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nutrition.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBookingsPaymentsLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Bookings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingReference = table.Column<string>(type: "nvarchar(30)", nullable: false),
                    PatientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DoctorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DoctorAvailabilitySlotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    SessionStartAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    SessionEndAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    HoldExpiresAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    SessionPriceSnapshot = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    CommissionRateSnapshot = table.Column<decimal>(type: "decimal(5,4)", nullable: false),
                    GrossAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    CommissionAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    DoctorNetAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    GoogleMeetUrl = table.Column<string>(type: "nvarchar(500)", nullable: true),
                    CancelledByRole = table.Column<string>(type: "nvarchar(20)", nullable: true),
                    CancellationReason = table.Column<string>(type: "nvarchar(500)", nullable: true),
                    CancelledAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    RefundEligibility = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bookings", x => x.Id);
                    table.CheckConstraint("CK_Bookings_CommissionAmount", "[CommissionAmount] >= 0");
                    table.CheckConstraint("CK_Bookings_CommissionRate", "[CommissionRateSnapshot] BETWEEN 0 AND 1");
                    table.CheckConstraint("CK_Bookings_DoctorNetAmount", "[DoctorNetAmount] >= 0");
                    table.CheckConstraint("CK_Bookings_GrossAmount", "[GrossAmount] > 0");
                    table.CheckConstraint("CK_Bookings_MoneySplit", "[GrossAmount] = [CommissionAmount] + [DoctorNetAmount]");
                    table.CheckConstraint("CK_Bookings_RefundEligibility", "[RefundEligibility] IN (0, 1)");
                    table.CheckConstraint("CK_Bookings_SessionPrice", "[SessionPriceSnapshot] > 0");
                    table.CheckConstraint("CK_Bookings_SessionRange", "[SessionEndAtUtc] > [SessionStartAtUtc]");
                    table.CheckConstraint("CK_Bookings_Status", "[Status] BETWEEN 0 AND 6");
                    table.ForeignKey(
                        name: "FK_Bookings_AspNetUsers_PatientId",
                        column: x => x.PatientId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Bookings_DoctorAvailabilitySlots_DoctorAvailabilitySlotId",
                        column: x => x.DoctorAvailabilitySlotId,
                        principalTable: "DoctorAvailabilitySlots",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Bookings_DoctorProfiles_DoctorId",
                        column: x => x.DoctorId,
                        principalTable: "DoctorProfiles",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateTable(
                name: "DoctorReviews",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PatientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DoctorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Rating = table.Column<byte>(type: "tinyint", nullable: false),
                    Comment = table.Column<string>(type: "nvarchar(1000)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DoctorReviews", x => x.Id);
                    table.CheckConstraint("CK_DoctorReviews_Rating", "[Rating] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_DoctorReviews_AspNetUsers_PatientId",
                        column: x => x.PatientId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_DoctorReviews_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_DoctorReviews_DoctorProfiles_DoctorId",
                        column: x => x.DoctorId,
                        principalTable: "DoctorProfiles",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateTable(
                name: "LedgerEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DoctorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PatientId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EntryType = table.Column<byte>(type: "tinyint", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    IsVoided = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    VoidReason = table.Column<string>(type: "nvarchar(250)", nullable: true),
                    ExternalTransferReference = table.Column<string>(type: "nvarchar(100)", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", nullable: true),
                    TriggeredByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordedByAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LedgerEntries", x => x.Id);
                    table.CheckConstraint("CK_LedgerEntries_Amount", "[Amount] > 0");
                    table.CheckConstraint("CK_LedgerEntries_EntryType", "[EntryType] BETWEEN 1 AND 6");
                    table.ForeignKey(
                        name: "FK_LedgerEntries_AspNetUsers_PatientId",
                        column: x => x.PatientId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_LedgerEntries_AspNetUsers_RecordedByAdminId",
                        column: x => x.RecordedByAdminId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_LedgerEntries_AspNetUsers_TriggeredByUserId",
                        column: x => x.TriggeredByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_LedgerEntries_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_LedgerEntries_DoctorProfiles_DoctorId",
                        column: x => x.DoctorId,
                        principalTable: "DoctorProfiles",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateTable(
                name: "ManualPayments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Method = table.Column<byte>(type: "tinyint", nullable: false),
                    ReferenceNumber = table.Column<string>(type: "nvarchar(100)", nullable: false),
                    ScreenshotFileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubmittedAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    ReviewStatus = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    ReviewedByAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ManualPayments", x => x.Id);
                    table.CheckConstraint("CK_ManualPayments_Method", "[Method] IN (1, 2)");
                    table.CheckConstraint("CK_ManualPayments_ReviewStatus", "[ReviewStatus] IN (0, 1, 2)");
                    table.CheckConstraint("CK_ManualPayments_SubmittedAmount", "[SubmittedAmount] > 0");
                    table.ForeignKey(
                        name: "FK_ManualPayments_AspNetUsers_ReviewedByAdminId",
                        column: x => x.ReviewedByAdminId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ManualPayments_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ManualPayments_StoredFiles_ScreenshotFileId",
                        column: x => x.ScreenshotFileId,
                        principalTable: "StoredFiles",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_Doctor",
                table: "Bookings",
                columns: new[] { "DoctorId", "SessionStartAtUtc" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_HoldExpiry",
                table: "Bookings",
                columns: new[] { "Status", "HoldExpiresAtUtc" },
                filter: "[Status] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_Patient",
                table: "Bookings",
                columns: new[] { "PatientId", "CreatedAtUtc" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "UX_Bookings_ActiveSlot",
                table: "Bookings",
                column: "DoctorAvailabilitySlotId",
                unique: true,
                filter: "[Status] IN (0, 1, 2, 3)");

            migrationBuilder.CreateIndex(
                name: "UX_Bookings_Reference",
                table: "Bookings",
                column: "BookingReference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DoctorReviews_Doctor",
                table: "DoctorReviews",
                columns: new[] { "DoctorId", "CreatedAtUtc" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_DoctorReviews_PatientId",
                table: "DoctorReviews",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "UX_DoctorReviews_BookingId",
                table: "DoctorReviews",
                column: "BookingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_Doctor",
                table: "LedgerEntries",
                columns: new[] { "DoctorId", "EntryType", "IsVoided", "CreatedAtUtc" },
                descending: new[] { false, false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_Patient",
                table: "LedgerEntries",
                columns: new[] { "PatientId", "EntryType", "CreatedAtUtc" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_RecordedByAdminId",
                table: "LedgerEntries",
                column: "RecordedByAdminId");

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_TriggeredByUserId",
                table: "LedgerEntries",
                column: "TriggeredByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_LedgerEntries_Booking_Type",
                table: "LedgerEntries",
                columns: new[] { "BookingId", "EntryType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ManualPayments_ReviewedByAdminId",
                table: "ManualPayments",
                column: "ReviewedByAdminId");

            migrationBuilder.CreateIndex(
                name: "IX_ManualPayments_ScreenshotFileId",
                table: "ManualPayments",
                column: "ScreenshotFileId");

            migrationBuilder.CreateIndex(
                name: "UX_ManualPayments_BookingId",
                table: "ManualPayments",
                column: "BookingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_ManualPayments_ReferenceNumber",
                table: "ManualPayments",
                column: "ReferenceNumber",
                unique: true,
                filter: "[ReferenceNumber] IS NOT NULL AND [ReviewStatus] IN (0, 1)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DoctorReviews");

            migrationBuilder.DropTable(
                name: "LedgerEntries");

            migrationBuilder.DropTable(
                name: "ManualPayments");

            migrationBuilder.DropTable(
                name: "Bookings");
        }
    }
}
