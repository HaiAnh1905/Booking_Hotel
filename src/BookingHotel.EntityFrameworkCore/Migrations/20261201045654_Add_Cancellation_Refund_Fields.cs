using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookingHotel.Migrations
{
    /// <inheritdoc />
    public partial class Add_Cancellation_Refund_Fields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CancellationRefundDueAmount",
                table: "AppBookings",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "CancellationRefundMethod",
                table: "AppBookings",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancellationRefundNotes",
                table: "AppBookings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CancellationRefundStatus",
                table: "AppBookings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "CancellationRefundedAt",
                table: "AppBookings",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CancellationRefundedByUserId",
                table: "AppBookings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancellationRefundedByUserName",
                table: "AppBookings",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CancellationRefundDueAmount",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "CancellationRefundMethod",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "CancellationRefundNotes",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "CancellationRefundStatus",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "CancellationRefundedAt",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "CancellationRefundedByUserId",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "CancellationRefundedByUserName",
                table: "AppBookings");
        }
    }
}
