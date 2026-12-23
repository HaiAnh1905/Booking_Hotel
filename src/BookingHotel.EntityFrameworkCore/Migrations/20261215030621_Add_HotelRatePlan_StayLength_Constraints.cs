using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookingHotel.Migrations
{
    /// <inheritdoc />
    public partial class Add_HotelRatePlan_StayLength_Constraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MaxNights",
                table: "AppHotelRatePlans",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MinNights",
                table: "AppHotelRatePlans",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MaxNights",
                table: "AppHotelRatePlans");

            migrationBuilder.DropColumn(
                name: "MinNights",
                table: "AppHotelRatePlans");
        }
    }
}
