using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;

#nullable disable

namespace Nutrition.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRestaurantsAndOffers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Restaurants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NameEn = table.Column<string>(type: "nvarchar(150)", nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(150)", nullable: false),
                    DescriptionEn = table.Column<string>(type: "nvarchar(1000)", nullable: true),
                    DescriptionAr = table.Column<string>(type: "nvarchar(1000)", nullable: true),
                    CityArea = table.Column<string>(type: "nvarchar(100)", nullable: false),
                    AddressLine = table.Column<string>(type: "nvarchar(300)", nullable: false),
                    Location = table.Column<Point>(type: "geography", nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(30)", nullable: true),
                    ImageFileId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovalStatus = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", nullable: true),
                    ApprovedByAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Restaurants", x => x.Id);
                    table.CheckConstraint("CK_Restaurants_ApprovalStatus", "[ApprovalStatus] IN (0, 1, 2)");
                    table.ForeignKey(
                        name: "FK_Restaurants_AspNetUsers_ApprovedByAdminId",
                        column: x => x.ApprovedByAdminId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Restaurants_AspNetUsers_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Restaurants_StoredFiles_ImageFileId",
                        column: x => x.ImageFileId,
                        principalTable: "StoredFiles",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "RestaurantOffers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RestaurantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TitleEn = table.Column<string>(type: "nvarchar(150)", nullable: false),
                    TitleAr = table.Column<string>(type: "nvarchar(150)", nullable: false),
                    DescriptionEn = table.Column<string>(type: "nvarchar(1000)", nullable: true),
                    DescriptionAr = table.Column<string>(type: "nvarchar(1000)", nullable: true),
                    DiscountLabel = table.Column<string>(type: "nvarchar(50)", nullable: true),
                    StartsAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    EndsAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    ApprovalStatus = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", nullable: true),
                    ApprovedByAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RestaurantOffers", x => x.Id);
                    table.CheckConstraint("CK_RestaurantOffers_ApprovalStatus", "[ApprovalStatus] IN (0, 1, 2)");
                    table.CheckConstraint("CK_RestaurantOffers_DateRange", "[EndsAtUtc] > [StartsAtUtc]");
                    table.ForeignKey(
                        name: "FK_RestaurantOffers_AspNetUsers_ApprovedByAdminId",
                        column: x => x.ApprovedByAdminId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_RestaurantOffers_Restaurants_RestaurantId",
                        column: x => x.RestaurantId,
                        principalTable: "Restaurants",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantOffers_Active",
                table: "RestaurantOffers",
                columns: new[] { "ApprovalStatus", "IsActive", "StartsAtUtc", "EndsAtUtc", "RestaurantId" });

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantOffers_ApprovedByAdminId",
                table: "RestaurantOffers",
                column: "ApprovedByAdminId");

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantOffers_RestaurantId",
                table: "RestaurantOffers",
                column: "RestaurantId");

            migrationBuilder.CreateIndex(
                name: "IX_Restaurants_ApprovedByAdminId",
                table: "Restaurants",
                column: "ApprovedByAdminId");

            migrationBuilder.CreateIndex(
                name: "IX_Restaurants_Filter",
                table: "Restaurants",
                columns: new[] { "ApprovalStatus", "IsActive", "CityArea" });

            migrationBuilder.CreateIndex(
                name: "IX_Restaurants_ImageFileId",
                table: "Restaurants",
                column: "ImageFileId");

            migrationBuilder.CreateIndex(
                name: "IX_Restaurants_OwnerUserId",
                table: "Restaurants",
                column: "OwnerUserId");

            migrationBuilder.Sql(
                "CREATE SPATIAL INDEX SX_Restaurants_Location ON dbo.Restaurants (Location) USING GEOGRAPHY_AUTO_GRID;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX SX_Restaurants_Location ON dbo.Restaurants;");

            migrationBuilder.DropTable(
                name: "RestaurantOffers");

            migrationBuilder.DropTable(
                name: "Restaurants");
        }
    }
}
