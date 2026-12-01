using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookingHotel.Migrations
{
    /// <inheritdoc />
    public partial class Add_Room_Assignment_Timeline_And_Turnover_Buffer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "PlannedCheckInDateTime",
                table: "AppRoomAssignments",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "PlannedCheckOutDateTime",
                table: "AppRoomAssignments",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<int>(
                name: "TurnoverBufferMinutes",
                table: "AppHotels",
                type: "int",
                nullable: false,
                defaultValue: 60);

            migrationBuilder.Sql(@"
UPDATE ra
SET
    ra.PlannedCheckInDateTime = DATEADD(SECOND,
        DATEDIFF(SECOND, CAST('00:00:00' AS TIME), COALESCE(h.StandardCheckInTime, CAST('14:00:00' AS TIME))),
        CAST(CAST(ra.FromDate AS DATE) AS DATETIME2)),
    ra.PlannedCheckOutDateTime = DATEADD(SECOND,
        DATEDIFF(SECOND, CAST('00:00:00' AS TIME), COALESCE(h.StandardCheckOutTime, CAST('12:00:00' AS TIME))),
        CAST(CAST(ra.ToDate AS DATE) AS DATETIME2))
FROM AppRoomAssignments ra
INNER JOIN AppBookings b ON b.Id = ra.BookingId
LEFT JOIN AppHotels h ON h.Id = b.HotelId
WHERE ra.PlannedCheckInDateTime < '1900-01-01'
   OR ra.PlannedCheckOutDateTime < '1900-01-01';

UPDATE b
SET b.RoomAssignmentStatus = CASE
    WHEN cnt.ActiveCount = 0 THEN 1
    WHEN cnt.ActiveCount < CASE WHEN b.RoomsCount > 0 THEN b.RoomsCount ELSE 1 END THEN 3
    ELSE 2
END
FROM AppBookings b
OUTER APPLY (
    SELECT COUNT(*) AS ActiveCount
    FROM AppRoomAssignments ra
    WHERE ra.BookingId = b.Id AND ra.IsActive = 1 AND ra.IsDeleted = 0
) cnt
WHERE b.IsDeleted = 0
  AND b.BookingStatus IN (1, 2, 3, 8);
");

            migrationBuilder.CreateIndex(
                name: "IX_AppRoomAssignments_Tenant_Room_Active_PlannedWindow",
                table: "AppRoomAssignments",
                columns: new[] { "TenantId", "RoomId", "IsActive", "PlannedCheckInDateTime", "PlannedCheckOutDateTime" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AppRoomAssignments_Tenant_Room_Active_PlannedWindow",
                table: "AppRoomAssignments");

            migrationBuilder.DropColumn(
                name: "PlannedCheckInDateTime",
                table: "AppRoomAssignments");

            migrationBuilder.DropColumn(
                name: "PlannedCheckOutDateTime",
                table: "AppRoomAssignments");

            migrationBuilder.DropColumn(
                name: "TurnoverBufferMinutes",
                table: "AppHotels");
        }
    }
}
