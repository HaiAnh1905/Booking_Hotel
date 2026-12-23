using System;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.Manager.Bookings;
using BookingHotel.Rooms;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Modularity;
using Volo.Abp.Timing;
using Volo.Abp.Users;
using Xunit;

namespace BookingHotel.Manager;

public abstract class ManagerBookingAppServiceTests<TStartupModule> : BookingHotelApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    protected IManagerBookingAppService ManagerBookingAppService { get; }
    protected IRepository<Hotel, Guid> HotelRepository { get; }
    protected IRepository<RoomType, Guid> RoomTypeRepository { get; }
    protected IRepository<Room, Guid> RoomRepository { get; }
    protected IRepository<Booking, Guid> BookingRepository { get; }
    protected IRepository<RoomAssignment, Guid> RoomAssignmentRepository { get; }
    protected IRepository<UserHotelAssignment, Guid> UserHotelAssignmentRepository { get; }
    protected IRepository<StayOperationAuditLog, Guid> StayAuditLogRepository { get; }
    protected ICurrentUser CurrentUser { get; }
    protected IClock Clock { get; }

    protected ManagerBookingAppServiceTests()
    {
        ManagerBookingAppService = GetRequiredService<IManagerBookingAppService>();
        HotelRepository = GetRequiredService<IRepository<Hotel, Guid>>();
        RoomTypeRepository = GetRequiredService<IRepository<RoomType, Guid>>();
        RoomRepository = GetRequiredService<IRepository<Room, Guid>>();
        BookingRepository = GetRequiredService<IRepository<Booking, Guid>>();
        RoomAssignmentRepository = GetRequiredService<IRepository<RoomAssignment, Guid>>();
        UserHotelAssignmentRepository = GetRequiredService<IRepository<UserHotelAssignment, Guid>>();
        StayAuditLogRepository = GetRequiredService<IRepository<StayOperationAuditLog, Guid>>();
        CurrentUser = GetRequiredService<ICurrentUser>();
        Clock = GetRequiredService<IClock>();
    }

    private async Task<(Hotel Hotel, RoomType RoomType, Room Room)> SeedManagerHotelAsync(bool assignCurrentUser = true)
    {
        var hotelId = Guid.NewGuid();
        var hotel = new Hotel(
            hotelId,
            "Manager Test Hotel",
            "MTH-" + hotelId.ToString("N")[..4].ToUpperInvariant(),
            "200 Hai Ba Trung",
            "Ha Noi",
            "02438999888",
            "mgr@bookinghotel.vn",
            4,
            10,
            "Hotel Manager");
        await HotelRepository.InsertAsync(hotel, autoSave: true);

        if (assignCurrentUser && CurrentUser.Id.HasValue)
        {
            await UserHotelAssignmentRepository.InsertAsync(
                new UserHotelAssignment(Guid.NewGuid(), CurrentUser.Id.Value, hotelId),
                autoSave: true);
        }

        var roomType = new RoomType(Guid.NewGuid(), hotelId, "Executive Twin", 800_000m);
        await RoomTypeRepository.InsertAsync(roomType, autoSave: true);

        var room = new Room(Guid.NewGuid(), hotelId, roomType.Id, "301", 3);
        await RoomRepository.InsertAsync(room, autoSave: true);

        return (hotel, roomType, room);
    }

    [Fact]
    public async Task Should_Create_Direct_Booking_And_Confirm_Or_Reject_Pending_Booking()
    {
        var (hotel, roomType, _) = await SeedManagerHotelAsync();
        var checkIn = Clock.Now.Date.AddDays(4);
        var checkOut = checkIn.AddDays(2);

        var direct = await ManagerBookingAppService.CreateDirectBookingAsync(new CreateDirectBookingDto
        {
            HotelId = hotel.Id,
            GuestFullName = "Corporate Guest",
            GuestPhone = "0901112233",
            GuestEmail = "corp@example.com",
            RoomTypeId = roomType.Id,
            CheckInDate = checkIn,
            CheckOutDate = checkOut,
            NumberOfRooms = 1,
            AgreedRatePerNight = 750_000m,
            DepositAmountReceived = 500_000m,
            ContractNotes = "VIP Corporate"
        });

        direct.IsDirectBooking.ShouldBeTrue();
        direct.BookingStatus.ShouldBe(BookingStatus.Confirmed);
        direct.TotalAmount.ShouldBe(1_500_000m);

        // Seed PendingConfirmation booking and confirm it
        var pending = new Booking(
            Guid.NewGuid(),
            hotel.Id,
            "BH-MGR-" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(),
            "Pending Guest",
            "0902223344",
            "pending@example.com",
            checkIn.AddDays(3),
            checkIn.AddDays(4),
            800_000m,
            0m,
            BookingStatus.PendingConfirmation,
            PaymentStatus.Unpaid,
            RoomAssignmentStatus.Unassigned,
            roomTypeId: roomType.Id);
        await BookingRepository.InsertAsync(pending, autoSave: true);

        var confirmed = await ManagerBookingAppService.ConfirmAsync(pending.Id, hotel.Id);
        confirmed.BookingStatus.ShouldBe(BookingStatus.Confirmed);

        // Seed another PendingConfirmation booking and reject it
        var toReject = new Booking(
            Guid.NewGuid(),
            hotel.Id,
            "BH-REJ-" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(),
            "Reject Guest",
            "0903334455",
            "reject@example.com",
            checkIn.AddDays(5),
            checkIn.AddDays(6),
            800_000m,
            0m,
            BookingStatus.PendingConfirmation,
            PaymentStatus.Unpaid,
            RoomAssignmentStatus.Unassigned,
            roomTypeId: roomType.Id);
        await BookingRepository.InsertAsync(toReject, autoSave: true);

        var rejected = await ManagerBookingAppService.RejectAsync(toReject.Id, new RejectBookingDto
        {
            HotelId = hotel.Id,
            Reason = "Room under urgent maintenance"
        });
        rejected.BookingStatus.ShouldBe(BookingStatus.Rejected);
        rejected.RejectionReason.ShouldBe("Room under urgent maintenance");
    }

    [Fact]
    public async Task Should_Mark_NoShow_Release_Room_And_Write_Audit_Log()
    {
        var (hotel, roomType, room) = await SeedManagerHotelAsync();
        var checkIn = Clock.Now.Date.AddDays(-1);
        var checkOut = checkIn.AddDays(2);

        var booking = new Booking(
            Guid.NewGuid(),
            hotel.Id,
            "BH-NOSHOW-" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant(),
            "NoShow Guest",
            "0904445566",
            "noshow@example.com",
            checkIn,
            checkOut,
            1_600_000m,
            800_000m,
            BookingStatus.Confirmed,
            PaymentStatus.PartiallyPaid,
            RoomAssignmentStatus.Assigned,
            roomTypeId: roomType.Id);
        await BookingRepository.InsertAsync(booking, autoSave: true);

        var assignment = new RoomAssignment(
            Guid.NewGuid(),
            booking.Id,
            room.Id,
            roomType.Id,
            checkIn,
            checkOut,
            isActive: true);
        await RoomAssignmentRepository.InsertAsync(assignment, autoSave: true);

        var result = await ManagerBookingAppService.MarkNoShowAsync(booking.Id, new MarkNoShowDto
        {
            HotelId = hotel.Id,
            WaivePenalty = true,
            PenaltyAmountOverride = 200_000m,
            WaivePenaltyReason = "VIP loyalty exception approved by GM"
        });

        result.BookingStatus.ShouldBe(BookingStatus.NoShow);
        result.PenaltyAmountApplied.ShouldBe(200_000m);
        result.ReleasedRoomNumbers.ShouldContain("301");

        var updatedAssignment = await RoomAssignmentRepository.GetAsync(assignment.Id);
        updatedAssignment.IsActive.ShouldBeFalse();

        var logs = await StayAuditLogRepository.GetListAsync(l => l.BookingId == booking.Id);
        logs.ShouldContain(l => l.ActionType == StayOperationAuditActionType.ManualNoShow);
    }

    [Fact]
    public async Task Should_Block_Cross_Hotel_Access_When_Booking_Belongs_To_Other_Hotel()
    {
        var (hotel1, _, _) = await SeedManagerHotelAsync();
        var (hotel2, roomType2, _) = await SeedManagerHotelAsync();

        var bookingInHotel2 = new Booking(
            Guid.NewGuid(),
            hotel2.Id,
            "BH-CROSS-" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant(),
            "Cross Guest",
            "0905556677",
            "cross@example.com",
            Clock.Now.Date.AddDays(2),
            Clock.Now.Date.AddDays(3),
            800_000m,
            0m,
            BookingStatus.Confirmed,
            PaymentStatus.Unpaid,
            RoomAssignmentStatus.Unassigned,
            roomTypeId: roomType2.Id);
        await BookingRepository.InsertAsync(bookingInHotel2, autoSave: true);

        await Should.ThrowAsync<BusinessException>(async () =>
        {
            await ManagerBookingAppService.GetAsync(bookingInHotel2.Id, hotel1.Id);
        });
    }
}
