using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nutrition.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNutritionWorkspaceFeatures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CarbsG",
                table: "MealLogs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FatG",
                table: "MealLogs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProteinG",
                table: "MealLogs",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BookingDietPlans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DoctorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PatientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", nullable: false),
                    DailyCalorieTarget = table.Column<int>(type: "int", nullable: false),
                    ProteinTargetG = table.Column<int>(type: "int", nullable: false),
                    WaterTargetMl = table.Column<int>(type: "int", nullable: false, defaultValue: 2500),
                    Notes = table.Column<string>(type: "nvarchar(2000)", nullable: true),
                    PdfFileId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingDietPlans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BookingDietPlans_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BookingDietPlans_StoredFiles_PdfFileId",
                        column: x => x.PdfFileId,
                        principalTable: "StoredFiles",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "BookingMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderRole = table.Column<string>(type: "nvarchar(30)", nullable: false),
                    SenderName = table.Column<string>(type: "nvarchar(150)", nullable: false),
                    Body = table.Column<string>(type: "nvarchar(1000)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingMessages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BookingMessages_AspNetUsers_SenderUserId",
                        column: x => x.SenderUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BookingMessages_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PatientFavoriteDoctors",
                columns: table => new
                {
                    PatientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DoctorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PatientFavoriteDoctors", x => new { x.PatientId, x.DoctorId });
                    table.ForeignKey(
                        name: "FK_PatientFavoriteDoctors_AspNetUsers_PatientId",
                        column: x => x.PatientId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PatientFavoriteDoctors_DoctorProfiles_DoctorId",
                        column: x => x.DoctorId,
                        principalTable: "DoctorProfiles",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateTable(
                name: "PatientHealthProfiles",
                columns: table => new
                {
                    PatientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HeightCm = table.Column<decimal>(type: "decimal(5,2)", nullable: true),
                    StartingWeightKg = table.Column<decimal>(type: "decimal(5,2)", nullable: true),
                    TargetWeightKg = table.Column<decimal>(type: "decimal(5,2)", nullable: true),
                    DailyCalorieTarget = table.Column<int>(type: "int", nullable: false, defaultValue: 1950),
                    ProteinTargetG = table.Column<int>(type: "int", nullable: false, defaultValue: 140),
                    CarbsTargetG = table.Column<int>(type: "int", nullable: false, defaultValue: 200),
                    FatTargetG = table.Column<int>(type: "int", nullable: false, defaultValue: 60),
                    GoalSummary = table.Column<string>(type: "nvarchar(200)", nullable: true),
                    Allergies = table.Column<string>(type: "nvarchar(500)", nullable: true),
                    MedicalNotes = table.Column<string>(type: "nvarchar(1000)", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PatientHealthProfiles", x => x.PatientId);
                    table.ForeignKey(
                        name: "FK_PatientHealthProfiles_AspNetUsers_PatientId",
                        column: x => x.PatientId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "RestaurantMenuItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RestaurantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(150)", nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(150)", nullable: false),
                    Calories = table.Column<int>(type: "int", nullable: false),
                    ProteinG = table.Column<int>(type: "int", nullable: false),
                    CarbsG = table.Column<int>(type: "int", nullable: false),
                    FatG = table.Column<int>(type: "int", nullable: false),
                    PriceEgp = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RestaurantMenuItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RestaurantMenuItems_Restaurants_RestaurantId",
                        column: x => x.RestaurantId,
                        principalTable: "Restaurants",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_BookingDietPlans_PdfFileId",
                table: "BookingDietPlans",
                column: "PdfFileId");

            migrationBuilder.CreateIndex(
                name: "UX_BookingDietPlans_Booking",
                table: "BookingDietPlans",
                column: "BookingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BookingMessages_Booking_Created",
                table: "BookingMessages",
                columns: new[] { "BookingId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_BookingMessages_SenderUserId",
                table: "BookingMessages",
                column: "SenderUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientFavoriteDoctors_DoctorId",
                table: "PatientFavoriteDoctors",
                column: "DoctorId");

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantMenuItems_Restaurant",
                table: "RestaurantMenuItems",
                columns: new[] { "RestaurantId", "IsActive" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BookingDietPlans");

            migrationBuilder.DropTable(
                name: "BookingMessages");

            migrationBuilder.DropTable(
                name: "PatientFavoriteDoctors");

            migrationBuilder.DropTable(
                name: "PatientHealthProfiles");

            migrationBuilder.DropTable(
                name: "RestaurantMenuItems");

            migrationBuilder.DropColumn(
                name: "CarbsG",
                table: "MealLogs");

            migrationBuilder.DropColumn(
                name: "FatG",
                table: "MealLogs");

            migrationBuilder.DropColumn(
                name: "ProteinG",
                table: "MealLogs");
        }
    }
}
