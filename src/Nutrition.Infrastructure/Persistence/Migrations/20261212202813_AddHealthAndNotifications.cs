using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nutrition.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddHealthAndNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DevicePushTokens",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FcmToken = table.Column<string>(type: "nvarchar(512)", nullable: false),
                    Platform = table.Column<byte>(type: "tinyint", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DevicePushTokens", x => x.Id);
                    table.CheckConstraint("CK_DevicePushTokens_Platform", "[Platform] IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_DevicePushTokens_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MealLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PatientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MealType = table.Column<byte>(type: "tinyint", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", nullable: false),
                    EstimatedCalories = table.Column<int>(type: "int", nullable: true),
                    LoggedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MealLogs", x => x.Id);
                    table.CheckConstraint("CK_MealLogs_MealType", "[MealType] BETWEEN 1 AND 4");
                    table.ForeignKey(
                        name: "FK_MealLogs_AspNetUsers_PatientId",
                        column: x => x.PatientId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "NotificationLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(50)", nullable: false),
                    TitleEn = table.Column<string>(type: "nvarchar(150)", nullable: false),
                    TitleAr = table.Column<string>(type: "nvarchar(150)", nullable: false),
                    BodyEn = table.Column<string>(type: "nvarchar(500)", nullable: false),
                    BodyAr = table.Column<string>(type: "nvarchar(500)", nullable: false),
                    ReferenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsRead = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NotificationLogs_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "WaterGoals",
                columns: table => new
                {
                    PatientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DailyTargetMl = table.Column<int>(type: "int", nullable: false, defaultValue: 2500),
                    ReminderEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ReminderIntervalMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 120),
                    QuietHoursStartLocal = table.Column<TimeOnly>(type: "time", nullable: false),
                    QuietHoursEndLocal = table.Column<TimeOnly>(type: "time", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WaterGoals", x => x.PatientId);
                    table.CheckConstraint("CK_WaterGoals_DailyTargetMl", "[DailyTargetMl] BETWEEN 500 AND 8000");
                    table.CheckConstraint("CK_WaterGoals_Interval", "[ReminderIntervalMinutes] BETWEEN 30 AND 360");
                    table.ForeignKey(
                        name: "FK_WaterGoals_AspNetUsers_PatientId",
                        column: x => x.PatientId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "WaterLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PatientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AmountMl = table.Column<int>(type: "int", nullable: false),
                    LoggedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WaterLogs", x => x.Id);
                    table.CheckConstraint("CK_WaterLogs_AmountMl", "[AmountMl] BETWEEN 50 AND 2000");
                    table.ForeignKey(
                        name: "FK_WaterLogs_AspNetUsers_PatientId",
                        column: x => x.PatientId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "WeightLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PatientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WeightKg = table.Column<decimal>(type: "decimal(5,2)", nullable: false),
                    LoggedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(300)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WeightLogs", x => x.Id);
                    table.CheckConstraint("CK_WeightLogs_WeightKg", "[WeightKg] BETWEEN 20 AND 350");
                    table.ForeignKey(
                        name: "FK_WeightLogs_AspNetUsers_PatientId",
                        column: x => x.PatientId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_DevicePushTokens_UserId",
                table: "DevicePushTokens",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UX_DevicePushTokens_Token",
                table: "DevicePushTokens",
                column: "FcmToken",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MealLogs_Patient_Logged",
                table: "MealLogs",
                columns: new[] { "PatientId", "LoggedAtUtc" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationLogs_User",
                table: "NotificationLogs",
                columns: new[] { "UserId", "IsRead", "CreatedAtUtc" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_WaterLogs_Patient_Logged",
                table: "WaterLogs",
                columns: new[] { "PatientId", "LoggedAtUtc" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_WeightLogs_Patient_Logged",
                table: "WeightLogs",
                columns: new[] { "PatientId", "LoggedAtUtc" },
                descending: new[] { false, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DevicePushTokens");

            migrationBuilder.DropTable(
                name: "MealLogs");

            migrationBuilder.DropTable(
                name: "NotificationLogs");

            migrationBuilder.DropTable(
                name: "WaterGoals");

            migrationBuilder.DropTable(
                name: "WaterLogs");

            migrationBuilder.DropTable(
                name: "WeightLogs");
        }
    }
}
