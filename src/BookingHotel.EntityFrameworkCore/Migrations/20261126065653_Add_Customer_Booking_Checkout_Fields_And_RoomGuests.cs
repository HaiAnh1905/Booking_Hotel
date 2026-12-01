using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookingHotel.Migrations
{
    /// <inheritdoc />
    public partial class Add_Customer_Booking_Checkout_Fields_And_RoomGuests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AdultsCount",
                table: "AppBookings",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<string>(
                name: "BookerCountry",
                table: "AppBookings",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ChildrenCount",
                table: "AppBookings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "ExpectedPaymentAmount",
                table: "AppBookings",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "IdempotencyKey",
                table: "AppBookings",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsBookingForSomeoneElse",
                table: "AppBookings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "PaymentPolicy",
                table: "AppBookings",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "PricingSnapshotJson",
                table: "AppBookings",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RatePlanCode",
                table: "AppBookings",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "RatePlanId",
                table: "AppBookings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RatePlanName",
                table: "AppBookings",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "RoomsCount",
                table: "AppBookings",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "AppBookingRoomGuests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoomIndex = table.Column<int>(type: "int", nullable: false),
                    GuestFullName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    GuestNationality = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    GuestContactInfo = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    IsSameAsBooker = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppBookingRoomGuests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppBookingRoomGuests_AppBookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "AppBookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppBookings_GuestId_CreationTime",
                table: "AppBookings",
                columns: new[] { "GuestId", "CreationTime" });

            migrationBuilder.CreateIndex(
                name: "UX_AppBookings_Guest_IdempotencyKey",
                table: "AppBookings",
                columns: new[] { "GuestId", "IdempotencyKey" },
                unique: true,
                filter: "[IdempotencyKey] IS NOT NULL AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_AppBookingRoomGuests_Booking_RoomIndex",
                table: "AppBookingRoomGuests",
                columns: new[] { "BookingId", "RoomIndex" },
                unique: true,
                filter: "[IsDeleted] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppBookingRoomGuests");

            migrationBuilder.DropIndex(
                name: "IX_AppBookings_GuestId_CreationTime",
                table: "AppBookings");

            migrationBuilder.DropIndex(
                name: "UX_AppBookings_Guest_IdempotencyKey",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "AdultsCount",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "BookerCountry",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "ChildrenCount",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "ExpectedPaymentAmount",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "IsBookingForSomeoneElse",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "PaymentPolicy",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "PricingSnapshotJson",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "RatePlanCode",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "RatePlanId",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "RatePlanName",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "RoomsCount",
                table: "AppBookings");
        }
    }
}
