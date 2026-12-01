using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookingHotel.Migrations
{
    /// <inheritdoc />
    public partial class Add_Early_CheckIn_Policy_And_Booking_Fields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllowEarlyCheckIn",
                table: "AppHotels",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<TimeSpan>(
                name: "EarliestAllowedCheckInTime",
                table: "AppHotels",
                type: "time",
                nullable: false,
                defaultValue: new TimeSpan(0, 6, 0, 0, 0));

            migrationBuilder.AddColumn<string>(
                name: "EarlyCheckInTiersJson",
                table: "AppHotels",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "EarlyCheckInApprovalTicketId",
                table: "AppBookings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "EarlyCheckInFee",
                table: "AppBookings",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "EarlyCheckInMinutes",
                table: "AppBookings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "EarlyCheckInOriginalFee",
                table: "AppBookings",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "EarlyCheckInWaived",
                table: "AppBookings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "EarlyCheckInWaivedByUserId",
                table: "AppBookings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EarlyCheckInWaivedByUserName",
                table: "AppBookings",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EarlyCheckInWaivedReason",
                table: "AppBookings",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsEarlyCheckIn",
                table: "AppBookings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_AppBookings_EarlyCheckInApprovalTicketId",
                table: "AppBookings",
                column: "EarlyCheckInApprovalTicketId",
                filter: "[EarlyCheckInApprovalTicketId] IS NOT NULL");

            migrationBuilder.Sql(@"
UPDATE [AppHotels]
SET
    [AllowEarlyCheckIn] = CASE
        WHEN [StandardCheckInTime] <= CAST('06:00:00' AS time) THEN CAST(0 AS bit)
        ELSE CAST(1 AS bit)
    END,
    [EarliestAllowedCheckInTime] = CASE
        WHEN [StandardCheckInTime] <= CAST('06:00:00' AS time) THEN CAST('00:00:00' AS time)
        ELSE CAST('06:00:00' AS time)
    END,
    [EarlyCheckInTiersJson] = CASE
        WHEN [StandardCheckInTime] > CAST('10:00:00' AS time) THEN
            N'[{""fromTime"":""06:00"",""toTime"":""10:00"",""feeType"":1,""feeValue"":50},{""fromTime"":""10:00"",""toTime"":""'
            + LEFT(CONVERT(varchar(8), [StandardCheckInTime], 108), 5)
            + N'"",""feeType"":1,""feeValue"":25}]'
        WHEN [StandardCheckInTime] > CAST('06:00:00' AS time) THEN
            N'[{""fromTime"":""06:00"",""toTime"":""'
            + LEFT(CONVERT(varchar(8), [StandardCheckInTime], 108), 5)
            + N'"",""feeType"":1,""feeValue"":25}]'
        ELSE N'[]'
    END
WHERE [EarlyCheckInTiersJson] IS NULL;
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AppBookings_EarlyCheckInApprovalTicketId",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "AllowEarlyCheckIn",
                table: "AppHotels");

            migrationBuilder.DropColumn(
                name: "EarliestAllowedCheckInTime",
                table: "AppHotels");

            migrationBuilder.DropColumn(
                name: "EarlyCheckInTiersJson",
                table: "AppHotels");

            migrationBuilder.DropColumn(
                name: "EarlyCheckInApprovalTicketId",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckInFee",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckInMinutes",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckInOriginalFee",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckInWaived",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckInWaivedByUserId",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckInWaivedByUserName",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckInWaivedReason",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "IsEarlyCheckIn",
                table: "AppBookings");
        }
    }
}
