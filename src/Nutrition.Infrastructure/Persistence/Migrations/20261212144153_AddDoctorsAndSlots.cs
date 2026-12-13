using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nutrition.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDoctorsAndSlots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StoredFiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Category = table.Column<byte>(type: "tinyint", nullable: false),
                    OriginalFileName = table.Column<string>(type: "nvarchar(255)", nullable: false),
                    RelativePath = table.Column<string>(type: "nvarchar(500)", nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256Hash = table.Column<string>(type: "nvarchar(64)", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StoredFiles", x => x.Id);
                    table.CheckConstraint("CK_StoredFiles_Category", "[Category] BETWEEN 1 AND 4");
                    table.CheckConstraint("CK_StoredFiles_SizeBytes", "[SizeBytes] > 0");
                    table.ForeignKey(
                        name: "FK_StoredFiles_AspNetUsers_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "DoctorProfiles",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Specialty = table.Column<string>(type: "nvarchar(120)", nullable: false),
                    Bio = table.Column<string>(type: "nvarchar(2000)", nullable: true),
                    SessionPriceEgp = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    SessionDurationMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 45),
                    LicenseNumber = table.Column<string>(type: "nvarchar(100)", nullable: false),
                    LicenseFileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AvatarFileId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovalStatus = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", nullable: true),
                    ApprovedByAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    AverageRating = table.Column<decimal>(type: "decimal(3,2)", nullable: false, defaultValue: 0m),
                    ReviewCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DoctorProfiles", x => x.UserId);
                    table.CheckConstraint("CK_DoctorProfiles_ApprovalStatus", "[ApprovalStatus] IN (0, 1, 2)");
                    table.CheckConstraint("CK_DoctorProfiles_ReviewCount", "[ReviewCount] >= 0");
                    table.CheckConstraint("CK_DoctorProfiles_SessionDuration", "[SessionDurationMinutes] BETWEEN 15 AND 180");
                    table.CheckConstraint("CK_DoctorProfiles_SessionPriceEgp", "[SessionPriceEgp] > 0");
                    table.ForeignKey(
                        name: "FK_DoctorProfiles_AspNetUsers_ApprovedByAdminId",
                        column: x => x.ApprovedByAdminId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_DoctorProfiles_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_DoctorProfiles_StoredFiles_AvatarFileId",
                        column: x => x.AvatarFileId,
                        principalTable: "StoredFiles",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_DoctorProfiles_StoredFiles_LicenseFileId",
                        column: x => x.LicenseFileId,
                        principalTable: "StoredFiles",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "DoctorAvailabilitySlots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DoctorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    EndAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    IsCancelledByDoctor = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DoctorAvailabilitySlots", x => x.Id);
                    table.CheckConstraint("CK_DoctorAvailabilitySlots_EndAfterStart", "[EndAtUtc] > [StartAtUtc]");
                    table.ForeignKey(
                        name: "FK_DoctorAvailabilitySlots_DoctorProfiles_DoctorId",
                        column: x => x.DoctorId,
                        principalTable: "DoctorProfiles",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateIndex(
                name: "UX_Slots_Doctor_Start",
                table: "DoctorAvailabilitySlots",
                columns: new[] { "DoctorId", "StartAtUtc" },
                unique: true,
                filter: "[IsCancelledByDoctor] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_DoctorProfiles_ApprovedByAdminId",
                table: "DoctorProfiles",
                column: "ApprovedByAdminId");

            migrationBuilder.CreateIndex(
                name: "IX_DoctorProfiles_AvatarFileId",
                table: "DoctorProfiles",
                column: "AvatarFileId");

            migrationBuilder.CreateIndex(
                name: "IX_DoctorProfiles_Directory",
                table: "DoctorProfiles",
                columns: new[] { "ApprovalStatus", "Specialty", "SessionPriceEgp" });

            migrationBuilder.CreateIndex(
                name: "IX_DoctorProfiles_LicenseFileId",
                table: "DoctorProfiles",
                column: "LicenseFileId");

            migrationBuilder.CreateIndex(
                name: "IX_DoctorProfiles_Rating",
                table: "DoctorProfiles",
                columns: new[] { "ApprovalStatus", "AverageRating" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_StoredFiles_OwnerUserId",
                table: "StoredFiles",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "UX_StoredFiles_RelativePath",
                table: "StoredFiles",
                column: "RelativePath",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DoctorAvailabilitySlots");

            migrationBuilder.DropTable(
                name: "DoctorProfiles");

            migrationBuilder.DropTable(
                name: "StoredFiles");
        }
    }
}
