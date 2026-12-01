using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookingHotel.Migrations
{
    /// <inheritdoc />
    public partial class Add_Frontdesk_Extend_Stay_And_Audit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TimeZoneId",
                table: "AppHotels",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "Asia/Ho_Chi_Minh");

            migrationBuilder.AlterColumn<string>(
                name: "PricingSnapshotJson",
                table: "AppBookings",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(4000)",
                oldMaxLength: 4000,
                oldNullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OutstandingAmountAtCheckout",
                table: "AppBookings",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OutstandingCheckoutApprovedByUserId",
                table: "AppBookings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OutstandingCheckoutApprovedByUserName",
                table: "AppBookings",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OutstandingCheckoutReason",
                table: "AppBookings",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "OutstandingCheckoutTime",
                table: "AppBookings",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AppBookingStayExtensions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    HotelId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreviousCheckOutDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NewCheckOutDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AddedNights = table.Column<int>(type: "int", nullable: false),
                    RoomsCount = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    PreviousRatePlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AppliedRatePlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RatePlanCodeSnapshot = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RatePlanNameSnapshot = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    IsAlternativeRatePlan = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DailyBreakdownJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PreviousTotalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AdditionalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    NewTotalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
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
                    table.PrimaryKey("PK_AppBookingStayExtensions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppBookingStayExtensions_AppBookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "AppBookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppStayOperationAuditLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    HotelId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ActionType = table.Column<int>(type: "int", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorUserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ActionTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    BeforeValueJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    AfterValueJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppStayOperationAuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppStayOperationAuditLogs_AppBookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "AppBookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppBookingStayExtensions_BookingId",
                table: "AppBookingStayExtensions",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_AppBookingStayExtensions_BookingId_CreationTime",
                table: "AppBookingStayExtensions",
                columns: new[] { "TenantId", "BookingId", "CreationTime" });

            migrationBuilder.CreateIndex(
                name: "IX_AppBookingStayExtensions_HotelId_CreationTime",
                table: "AppBookingStayExtensions",
                columns: new[] { "TenantId", "HotelId", "CreationTime" });

            migrationBuilder.CreateIndex(
                name: "IX_AppStayOperationAuditLogs_BookingId",
                table: "AppStayOperationAuditLogs",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_AppStayOperationAuditLogs_BookingId_ActionTime",
                table: "AppStayOperationAuditLogs",
                columns: new[] { "TenantId", "BookingId", "ActionTime" });

            migrationBuilder.CreateIndex(
                name: "IX_AppStayOperationAuditLogs_HotelId_ActionTime",
                table: "AppStayOperationAuditLogs",
                columns: new[] { "TenantId", "HotelId", "ActionTime" });

            migrationBuilder.CreateIndex(
                name: "IX_AppStayOperationAuditLogs_HotelId_ActionType_ActionTime",
                table: "AppStayOperationAuditLogs",
                columns: new[] { "TenantId", "HotelId", "ActionType", "ActionTime" });

            // Q4 + A1: Backfill 1 historical Succeeded PaymentTransaction for legacy Paid / PartiallyPaid bookings created before RM-016
            migrationBuilder.Sql(@"
INSERT INTO AppPaymentTransactions (
    Id,
    TenantId,
    BookingId,
    HotelId,
    TransactionCode,
    Channel,
    Method,
    Amount,
    Currency,
    Status,
    GatewayResponseCode,
    Notes,
    PaidAt,
    ExtraProperties,
    ConcurrencyStamp,
    CreationTime,
    IsDeleted
)
SELECT
    NEWID(),
    b.TenantId,
    b.Id,
    b.HotelId,
    'MIG-' + UPPER(LEFT(REPLACE(CONVERT(varchar(36), b.Id), '-', ''), 12)),
    2,
    3,
    CASE WHEN b.PaymentStatus = 3 THEN b.TotalAmount ELSE b.DepositAmount END,
    'VND',
    2,
    'BACKFILL',
    N'Backfill legacy paid booking (RM-017)',
    COALESCE(b.ActualCheckInTime, b.CreationTime),
    '{}',
    LOWER(REPLACE(CONVERT(varchar(36), NEWID()), '-', '')),
    b.CreationTime,
    0
FROM AppBookings b
WHERE b.IsDeleted = 0
  AND ((b.PaymentStatus = 3 AND b.TotalAmount > 0) OR (b.PaymentStatus = 2 AND b.DepositAmount > 0))
  AND NOT EXISTS (
      SELECT 1
      FROM AppPaymentTransactions pt
      WHERE pt.BookingId = b.Id
        AND pt.Status = 2
        AND pt.IsDeleted = 0
  );
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppBookingStayExtensions");

            migrationBuilder.DropTable(
                name: "AppStayOperationAuditLogs");

            migrationBuilder.DropColumn(
                name: "TimeZoneId",
                table: "AppHotels");

            migrationBuilder.DropColumn(
                name: "OutstandingAmountAtCheckout",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "OutstandingCheckoutApprovedByUserId",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "OutstandingCheckoutApprovedByUserName",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "OutstandingCheckoutReason",
                table: "AppBookings");

            migrationBuilder.DropColumn(
                name: "OutstandingCheckoutTime",
                table: "AppBookings");

            migrationBuilder.AlterColumn<string>(
                name: "PricingSnapshotJson",
                table: "AppBookings",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);
        }
    }
}
