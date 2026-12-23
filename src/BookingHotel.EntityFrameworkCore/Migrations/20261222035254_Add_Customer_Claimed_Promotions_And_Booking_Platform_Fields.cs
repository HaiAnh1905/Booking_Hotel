using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookingHotel.Migrations
{
    /// <inheritdoc />
    public partial class Add_Customer_Claimed_Promotions_And_Booking_Platform_Fields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "PlatformDiscountAmount",
                table: "AppBookings",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "PlatformPromotionCode",
                table: "AppBookings",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PlatformPromotionId",
                table: "AppBookings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AppCustomerClaimedPromotions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlatformPromotionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppCustomerClaimedPromotions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppCustomerClaimedPromotions_AppPlatformPromotions_PlatformPromotionId",
                        column: x => x.PlatformPromotionId,
                        principalTable: "AppPlatformPromotions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppBookings_PlatformPromotion_Guest",
                table: "AppBookings",
                columns: new[] { "PlatformPromotionId", "GuestId" },
                filter: "[PlatformPromotionId] IS NOT NULL AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_AppCustomerClaimedPromotions_PlatformPromotionId",
                table: "AppCustomerClaimedPromotions",
                column: "PlatformPromotionId");

            migrationBuilder.CreateIndex(
                name: "IX_AppCustomerClaimedPromotions_User",
                table: "AppCustomerClaimedPromotions",
                columns: new[] { "UserId", "CreationTime" });

            migrationBuilder.CreateIndex(
                name: "UX_AppCustomerClaimedPromotions_User_Promo",
                table: "AppCustomerClaimedPromotions",
                columns: new[] { "UserId", "PlatformPromotionId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppCustomerClaimedPromotions");

            migrationBuilder.DropIndex(
                name: "IX_AppBookings_PlatformPromotion_Guest",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "PlatformDiscountAmount",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "PlatformPromotionCode",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "PlatformPromotionId",
                table: "AppBookings");
        }
    }
}
