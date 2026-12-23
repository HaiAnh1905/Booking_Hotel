using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookingHotel.Migrations
{
    /// <inheritdoc />
    public partial class Extend_Review_Moderation_And_Edit_Fields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EditCount",
                table: "AppReviews",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "HiddenAt",
                table: "AppReviews",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "HiddenById",
                table: "AppReviews",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HiddenReason",
                table: "AppReviews",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsAnonymous",
                table: "AppReviews",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsHidden",
                table: "AppReviews",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastEditedAt",
                table: "AppReviews",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppReviews_Hotel_Visible_Created",
                table: "AppReviews",
                columns: new[] { "HotelId", "IsHidden", "CreationTime" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AppReviews_Hotel_Visible_Created",
                table: "AppReviews");

            migrationBuilder.DropColumn(
                name: "EditCount",
                table: "AppReviews");

            migrationBuilder.DropColumn(
                name: "HiddenAt",
                table: "AppReviews");

            migrationBuilder.DropColumn(
                name: "HiddenById",
                table: "AppReviews");

            migrationBuilder.DropColumn(
                name: "HiddenReason",
                table: "AppReviews");

            migrationBuilder.DropColumn(
                name: "IsAnonymous",
                table: "AppReviews");

            migrationBuilder.DropColumn(
                name: "IsHidden",
                table: "AppReviews");

            migrationBuilder.DropColumn(
                name: "LastEditedAt",
                table: "AppReviews");
        }
    }
}
