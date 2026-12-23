using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookingHotel.Migrations
{
    /// <inheritdoc />
    public partial class Add_Booking_Promotion_Fields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "DiscountAmount",
                table: "AppBookings",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OriginalTotalAmount",
                table: "AppBookings",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "PromotionCode",
                table: "AppBookings",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PromotionId",
                table: "AppBookings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppBookings_Promotion_Guest",
                table: "AppBookings",
                columns: new[] { "PromotionId", "GuestId" },
                filter: "[PromotionId] IS NOT NULL AND [IsDeleted] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AppBookings_Promotion_Guest",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "DiscountAmount",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "OriginalTotalAmount",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "PromotionCode",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "PromotionId",
                table: "AppBookings");
        }
    }
}
