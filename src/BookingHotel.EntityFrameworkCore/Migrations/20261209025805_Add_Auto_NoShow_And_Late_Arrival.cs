using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookingHotel.Migrations
{
    /// <inheritdoc />
    public partial class Add_Auto_NoShow_And_Late_Arrival : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AutoNoShowEnabled",
                table: "AppHotels",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "NoShowCutoffNextDay",
                table: "AppHotels",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<TimeSpan>(
                name: "NoShowCutoffTime",
                table: "AppHotels",
                type: "time",
                nullable: false,
                defaultValue: new TimeSpan(0, 23, 59, 0, 0));

            migrationBuilder.AddColumn<bool>(
                name: "IsAutoNoShow",
                table: "AppBookings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsLateArrivalGuaranteed",
                table: "AppBookings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "LateArrivalHoldUntil",
                table: "AppBookings",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LateArrivalNotes",
                table: "AppBookings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "NoShowProcessedAt",
                table: "AppBookings",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NoShowReason",
                table: "AppBookings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "NoShowReinstatedAt",
                table: "AppBookings",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppBookings_Hotel_Status_CheckInDate",
                table: "AppBookings",
                columns: new[] { "HotelId", "BookingStatus", "CheckInDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AppBookings_Hotel_Status_CheckInDate",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "AutoNoShowEnabled",
                table: "AppHotels");

            migrationBuilder.DropColumn(
                name: "NoShowCutoffNextDay",
                table: "AppHotels");

            migrationBuilder.DropColumn(
                name: "NoShowCutoffTime",
                table: "AppHotels");

            migrationBuilder.DropColumn(
                name: "IsAutoNoShow",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "IsLateArrivalGuaranteed",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "LateArrivalHoldUntil",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "LateArrivalNotes",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "NoShowProcessedAt",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "NoShowReason",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "NoShowReinstatedAt",
                table: "AppBookings");
        }
    }
}
