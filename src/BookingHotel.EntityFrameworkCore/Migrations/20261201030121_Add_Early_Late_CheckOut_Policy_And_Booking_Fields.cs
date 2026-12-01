using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookingHotel.Migrations
{
    /// <inheritdoc />
    public partial class Add_Early_Late_CheckOut_Policy_And_Booking_Fields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllowLateCheckOut",
                table: "AppHotels",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "CheckOutAlertLeadMinutes",
                table: "AppHotels",
                type: "int",
                nullable: false,
                defaultValue: 60);

            migrationBuilder.AddColumn<int>(
                name: "CheckOutGraceMinutes",
                table: "AppHotels",
                type: "int",
                nullable: false,
                defaultValue: 15);

            migrationBuilder.AddColumn<int>(
                name: "EarlyCheckOutPenaltyType",
                table: "AppHotels",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "EarlyCheckOutPenaltyValue",
                table: "AppHotels",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "LateCheckOutTiersJson",
                table: "AppHotels",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<TimeSpan>(
                name: "LatestAllowedCheckOutTime",
                table: "AppHotels",
                type: "time",
                nullable: false,
                defaultValue: new TimeSpan(0, 21, 0, 0, 0));

            migrationBuilder.AddColumn<TimeSpan>(
                name: "ApprovedLateCheckOutTime",
                table: "AppBookings",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "EarlyCheckOutApprovalTicketId",
                table: "AppBookings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "EarlyCheckOutOriginalPenaltyAmount",
                table: "AppBookings",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "EarlyCheckOutPenaltyAmount",
                table: "AppBookings",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "EarlyCheckOutPenaltyWaived",
                table: "AppBookings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "EarlyCheckOutPenaltyWaivedByUserId",
                table: "AppBookings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EarlyCheckOutPenaltyWaivedByUserName",
                table: "AppBookings",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EarlyCheckOutPenaltyWaivedReason",
                table: "AppBookings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "EarlyCheckOutRefundDueAmount",
                table: "AppBookings",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "EarlyCheckOutRefundMethod",
                table: "AppBookings",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EarlyCheckOutRefundNotes",
                table: "AppBookings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EarlyCheckOutRefundStatus",
                table: "AppBookings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "EarlyCheckOutRefundedAt",
                table: "AppBookings",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "EarlyCheckOutRefundedByUserId",
                table: "AppBookings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EarlyCheckOutRefundedByUserName",
                table: "AppBookings",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EarlyCheckOutReleasedNights",
                table: "AppBookings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsEarlyCheckOut",
                table: "AppBookings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsLateCheckOut",
                table: "AppBookings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "LateCheckOutApprovalTicketId",
                table: "AppBookings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LateCheckOutFee",
                table: "AppBookings",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "LateCheckOutMinutes",
                table: "AppBookings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "LateCheckOutOriginalFee",
                table: "AppBookings",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "LateCheckOutWaived",
                table: "AppBookings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "LateCheckOutWaivedByUserId",
                table: "AppBookings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LateCheckOutWaivedByUserName",
                table: "AppBookings",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LateCheckOutWaivedReason",
                table: "AppBookings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "OriginalCheckOutDate",
                table: "AppBookings",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppBookings_EarlyCheckOutApprovalTicketId",
                table: "AppBookings",
                column: "EarlyCheckOutApprovalTicketId",
                filter: "[EarlyCheckOutApprovalTicketId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AppBookings_LateCheckOutApprovalTicketId",
                table: "AppBookings",
                column: "LateCheckOutApprovalTicketId",
                filter: "[LateCheckOutApprovalTicketId] IS NOT NULL");

            // Backfill default 3-tier Late Check-out policy for existing hotels
            migrationBuilder.Sql(@"
UPDATE AppHotels
SET LateCheckOutTiersJson = CASE
    WHEN StandardCheckOutTime < CAST('15:00:00' AS time) THEN
        N'[{""fromTime"":""' + LEFT(CONVERT(varchar(8), StandardCheckOutTime, 108), 5) + N'"",""toTime"":""15:00"",""feeType"":1,""feeValue"":30},{""fromTime"":""15:00"",""toTime"":""18:00"",""feeType"":1,""feeValue"":50},{""fromTime"":""18:00"",""toTime"":""21:00"",""feeType"":1,""feeValue"":100}]'
    WHEN StandardCheckOutTime < CAST('18:00:00' AS time) THEN
        N'[{""fromTime"":""' + LEFT(CONVERT(varchar(8), StandardCheckOutTime, 108), 5) + N'"",""toTime"":""18:00"",""feeType"":1,""feeValue"":50},{""fromTime"":""18:00"",""toTime"":""21:00"",""feeType"":1,""feeValue"":100}]'
    WHEN StandardCheckOutTime < CAST('21:00:00' AS time) THEN
        N'[{""fromTime"":""' + LEFT(CONVERT(varchar(8), StandardCheckOutTime, 108), 5) + N'"",""toTime"":""21:00"",""feeType"":1,""feeValue"":100}]'
    ELSE N'[]'
END,
AllowLateCheckOut = CASE WHEN StandardCheckOutTime >= CAST('21:00:00' AS time) THEN 0 ELSE 1 END
WHERE LateCheckOutTiersJson IS NULL;
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AppBookings_EarlyCheckOutApprovalTicketId",
                table: "AppBookings");

            migrationBuilder.DropIndex(
                name: "IX_AppBookings_LateCheckOutApprovalTicketId",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "AllowLateCheckOut",
                table: "AppHotels");

            migrationBuilder.DropColumn(
                name: "CheckOutAlertLeadMinutes",
                table: "AppHotels");

            migrationBuilder.DropColumn(
                name: "CheckOutGraceMinutes",
                table: "AppHotels");

            migrationBuilder.DropColumn(
                name: "EarlyCheckOutPenaltyType",
                table: "AppHotels");

            migrationBuilder.DropColumn(
                name: "EarlyCheckOutPenaltyValue",
                table: "AppHotels");

            migrationBuilder.DropColumn(
                name: "LateCheckOutTiersJson",
                table: "AppHotels");

            migrationBuilder.DropColumn(
                name: "LatestAllowedCheckOutTime",
                table: "AppHotels");

            migrationBuilder.DropColumn(
                name: "ApprovedLateCheckOutTime",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckOutApprovalTicketId",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckOutOriginalPenaltyAmount",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckOutPenaltyAmount",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckOutPenaltyWaived",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckOutPenaltyWaivedByUserId",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckOutPenaltyWaivedByUserName",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckOutPenaltyWaivedReason",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckOutRefundDueAmount",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckOutRefundMethod",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckOutRefundNotes",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckOutRefundStatus",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckOutRefundedAt",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckOutRefundedByUserId",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckOutRefundedByUserName",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "EarlyCheckOutReleasedNights",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "IsEarlyCheckOut",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "IsLateCheckOut",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "LateCheckOutApprovalTicketId",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "LateCheckOutFee",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "LateCheckOutMinutes",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "LateCheckOutOriginalFee",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "LateCheckOutWaived",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "LateCheckOutWaivedByUserId",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "LateCheckOutWaivedByUserName",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "LateCheckOutWaivedReason",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "OriginalCheckOutDate",
                table: "AppBookings");
        }
    }
}
