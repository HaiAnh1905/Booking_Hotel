using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookingHotel.Migrations
{
    /// <inheritdoc />
    public partial class Add_Booking_Room_Additions_And_Parent_Link : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ParentBookingId",
                table: "AppBookings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AppBookingRoomAdditions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    HotelId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParentBookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LinkedBookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LinkedBookingCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Mode = table.Column<int>(type: "int", nullable: false),
                    RoomTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoomTypeNameSnapshot = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    AppliedRatePlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RatePlanCodeSnapshot = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RatePlanNameSnapshot = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    CheckInDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CheckOutDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Nights = table.Column<int>(type: "int", nullable: false),
                    AddedRoomsCount = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    AssignedRoomNumbersSnapshot = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DailyBreakdownJson = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "[]"),
                    AdditionalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ProcessedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProcessedByUserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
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
                    table.PrimaryKey("PK_AppBookingRoomAdditions", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppBookings_ParentBookingId",
                table: "AppBookings",
                column: "ParentBookingId",
                filter: "[ParentBookingId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AppBookingRoomAdditions_HotelId_ParentBookingId",
                table: "AppBookingRoomAdditions",
                columns: new[] { "HotelId", "ParentBookingId" });

            migrationBuilder.CreateIndex(
                name: "IX_AppBookingRoomAdditions_LinkedBookingId",
                table: "AppBookingRoomAdditions",
                column: "LinkedBookingId",
                filter: "[LinkedBookingId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppBookingRoomAdditions");

            migrationBuilder.DropIndex(
                name: "IX_AppBookings_ParentBookingId",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "ParentBookingId",
                table: "AppBookings");
        }
    }
}
