using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.PublicBookings.Dtos;
using BookingHotel.Rooms;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Modularity;
using Volo.Abp.Security.Claims;
using Volo.Abp.Timing;
using Volo.Abp.Users;
using Xunit;

namespace BookingHotel.PublicBookings;

public abstract class CustomerBookingAppServiceTests<TStartupModule> : BookingHotelApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    protected ICustomerBookingAppService CustomerBookingAppService { get; }
    protected IRepository<Hotel, Guid> HotelRepository { get; }
    protected IRepository<RoomType, Guid> RoomTypeRepository { get; }
    protected IRepository<Room, Guid> RoomRepository { get; }
    protected IRepository<RatePlan, Guid> RatePlanRepository { get; }
    protected IRepository<HotelRatePlan, Guid> HotelRatePlanRepository { get; }
    protected IRepository<Booking, Guid> BookingRepository { get; }
    protected ICurrentUser CurrentUser { get; }
    protected ICurrentPrincipalAccessor PrincipalAccessor { get; }
    protected IClock Clock { get; }

    protected CustomerBookingAppServiceTests()
    {
        CustomerBookingAppService = GetRequiredService<ICustomerBookingAppService>();
        HotelRepository = GetRequiredService<IRepository<Hotel, Guid>>();
        RoomTypeRepository = GetRequiredService<IRepository<RoomType, Guid>>();
        RoomRepository = GetRequiredService<IRepository<Room, Guid>>();
        RatePlanRepository = GetRequiredService<IRepository<RatePlan, Guid>>();
        HotelRatePlanRepository = GetRequiredService<IRepository<HotelRatePlan, Guid>>();
        BookingRepository = GetRequiredService<IRepository<Booking, Guid>>();
        CurrentUser = GetRequiredService<ICurrentUser>();
        PrincipalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
        Clock = GetRequiredService<IClock>();
    }

    private IDisposable ActAsUser(Guid userId, Guid? tenantId, params string[] roles)
    {
        var claims = new List<Claim>
        {
            new Claim(AbpClaimTypes.UserId, userId.ToString()),
            new Claim(AbpClaimTypes.UserName, $"user_{userId:N}"),
            new Claim(AbpClaimTypes.Email, $"user_{userId:N}@example.com")
        };
        if (tenantId.HasValue)
        {
            claims.Add(new Claim(AbpClaimTypes.TenantId, tenantId.Value.ToString()));
        }
        foreach (var role in roles)
        {
            claims.Add(new Claim(AbpClaimTypes.Role, role));
        }

        return PrincipalAccessor.Change(new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth")));
    }

    private IDisposable ActAsCustomer(Guid? userId = null) =>
        ActAsUser(userId ?? Guid.NewGuid(), tenantId: null, BookingHotelRoleConsts.Customer);

    private async Task<(Hotel Hotel, RoomType RoomType, RatePlan RatePlan)> SeedBookableHotelAsync(int physicalRoomCount = 1)
    {
        var hotelId = Guid.NewGuid();
        var hotel = new Hotel(
            hotelId,
            "Customer Test Resort",
            "CTR-" + hotelId.ToString("N")[..4].ToUpperInvariant(),
            "99 Tran Phu",
            "Da Nang",
            "02361234567",
            "resort@bookinghotel.vn",
            5,
            physicalRoomCount,
            "Resort Manager");
        await HotelRepository.InsertAsync(hotel, autoSave: true);

        var roomType = new RoomType(Guid.NewGuid(), hotelId, "Ocean Suite", 1_000_000m);
        await RoomTypeRepository.InsertAsync(roomType, autoSave: true);

        for (var i = 1; i <= physicalRoomCount; i++)
        {
            await RoomRepository.InsertAsync(
                new Room(Guid.NewGuid(), hotelId, roomType.Id, $"{100 + i}", 1),
                autoSave: true);
        }

        var ratePlan = new RatePlan(
            Guid.NewGuid(),
            "Flexible Standard",
            "FLX_" + hotelId.ToString("N")[..4].ToUpperInvariant(),
            "Free cancel 24h",
            isRefundable: true,
            includesBreakfast: true,
            cancellationCutoffHours: 24,
            defaultPriceAdjustmentPercent: 0m);
        await RatePlanRepository.InsertAsync(ratePlan, autoSave: true);

        await HotelRatePlanRepository.InsertAsync(
            new HotelRatePlan(Guid.NewGuid(), hotelId, roomType.Id, ratePlan.Id, isActive: true),
            autoSave: true);

        return (hotel, roomType, ratePlan);
    }

    private CreateCustomerBookingInput BuildCreateInput(
        Guid hotelId,
        Guid roomTypeId,
        Guid ratePlanId,
        DateTime checkIn,
        DateTime checkOut,
        string? idempotencyKey = null)
    {
        var nights = Math.Max(1, (checkOut.Date - checkIn.Date).Days);
        return new CreateCustomerBookingInput
        {
            IdempotencyKey = idempotencyKey ?? Guid.NewGuid().ToString("N"),
            ExpectedTotalAmount = nights * 1_000_000m,
            HotelId = hotelId,
            RoomTypeId = roomTypeId,
            RatePlanId = ratePlanId,
            CheckInDate = checkIn,
            CheckOutDate = checkOut,
            Adults = 2,
            Children = 0,
            Rooms = 1,
            Booker = new BookerInfoInput
            {
                FullName = "Tran Thi Khach",
                Email = "khach@example.com",
                Phone = "0909888777"
            },
            AcceptedBookingTerms = true,
            AcceptedCancellationAndPaymentPolicy = true
        };
    }

    [Fact]
    public async Task Should_Create_Booking_Respect_Idempotency_And_Block_Overbooking()
    {
        var (hotel, roomType, ratePlan) = await SeedBookableHotelAsync(physicalRoomCount: 1);
        var checkIn = Clock.Now.Date.AddDays(5);
        var checkOut = checkIn.AddDays(2);
        var idempKey = "IDEMP-" + Guid.NewGuid().ToString("N")[..12];

        using (ActAsCustomer())
        {
            // 1. Create first booking
            var created = await CustomerBookingAppService.CreateAsync(
                BuildCreateInput(hotel.Id, roomType.Id, ratePlan.Id, checkIn, checkOut, idempKey));

            created.Id.ShouldNotBe(Guid.Empty);
            created.BookingCode.ShouldStartWith("BH-");
            created.Nights.ShouldBe(2);
            created.TotalAmount.ShouldBe(2_000_000m);

            // 2. Same IdempotencyKey returns existing booking without duplicate
            var duplicate = await CustomerBookingAppService.CreateAsync(
                BuildCreateInput(hotel.Id, roomType.Id, ratePlan.Id, checkIn, checkOut, idempKey));
            duplicate.Id.ShouldBe(created.Id);

            // 3. Second distinct booking on same dates with only 1 physical room -> sold out!
            await Should.ThrowAsync<BusinessException>(async () =>
            {
                await CustomerBookingAppService.CreateAsync(
                    BuildCreateInput(hotel.Id, roomType.Id, ratePlan.Id, checkIn, checkOut, "NEW-KEY-" + Guid.NewGuid().ToString("N")[..8]));
            });
        }
    }

    [Fact]
    public async Task Should_Cancel_Own_Booking_And_Block_Cross_Customer_Idor()
    {
        var (hotel, roomType, ratePlan) = await SeedBookableHotelAsync(physicalRoomCount: 2);
        var checkIn = Clock.Now.Date.AddDays(6);
        var checkOut = checkIn.AddDays(1);

        using (ActAsCustomer())
        {
            var created = await CustomerBookingAppService.CreateAsync(
                BuildCreateInput(hotel.Id, roomType.Id, ratePlan.Id, checkIn, checkOut));

            await CustomerBookingAppService.CancelAsync(created.Id, new CancelCustomerBookingInput
            {
                Reason = "Change of travel plans"
            });
            var persistedAfterCancel = await WithUnitOfWorkAsync(() => BookingRepository.GetAsync(created.Id));
            persistedAfterCancel.BookingStatus.ShouldBe(BookingStatus.Cancelled);

            // Seed a booking owned by another customer -> must reject GetDetailAsync (IDOR protection)
            var otherBooking = new Booking(
                Guid.NewGuid(),
                hotel.Id,
                "BH-IDOR-" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(),
                "Other Guest",
                "0912345678",
                "other@example.com",
                checkIn,
                checkOut,
                1_000_000m,
                0m,
                BookingStatus.Confirmed,
                PaymentStatus.Unpaid,
                RoomAssignmentStatus.Unassigned,
                guestId: Guid.NewGuid(),
                roomTypeId: roomType.Id);
            await BookingRepository.InsertAsync(otherBooking, autoSave: true);

            await Should.ThrowAsync<Exception>(async () =>
            {
                await CustomerBookingAppService.GetDetailAsync(otherBooking.Id);
            });
        }
    }

    [Fact]
    public async Task Should_Reject_Prepare_And_Create_Booking_For_All_Non_Customer_Roles()
    {
        var (hotel, roomType, ratePlan) = await SeedBookableHotelAsync(physicalRoomCount: 3);
        var checkIn = Clock.Now.Date.AddDays(7);
        var checkOut = checkIn.AddDays(1);
        var tenantId = Guid.NewGuid();

        var forbiddenIdentities = new (Guid? TenantId, string[] Roles)[]
        {
            (null, new[] { "admin" }),
            (null, new[] { BookingHotelRoleConsts.SystemAdmin }),
            (tenantId, new[] { BookingHotelRoleConsts.TenantAdmin }),
            (tenantId, new[] { BookingHotelRoleConsts.HotelManager }),
            (tenantId, new[] { BookingHotelRoleConsts.Receptionist }),
            (null, new[] { BookingHotelRoleConsts.Customer, BookingHotelRoleConsts.HotelManager }),
            (tenantId, new[] { BookingHotelRoleConsts.Customer }),
            (null, Array.Empty<string>())
        };

        foreach (var (tid, roles) in forbiddenIdentities)
        {
            using (ActAsUser(Guid.NewGuid(), tid, roles))
            {
                var prepareEx = await Should.ThrowAsync<BusinessException>(async () =>
                {
                    await CustomerBookingAppService.PrepareAsync(new PrepareCustomerBookingInput
                    {
                        HotelId = hotel.Id,
                        RoomTypeId = roomType.Id,
                        RatePlanId = ratePlan.Id,
                        CheckInDate = checkIn,
                        CheckOutDate = checkOut,
                        Adults = 2,
                        Children = 0,
                        Rooms = 1
                    });
                });
                prepareEx.Code.ShouldBe("BookingHotel:CustomerOnlyBookingAllowed");

                var createEx = await Should.ThrowAsync<BusinessException>(async () =>
                {
                    await CustomerBookingAppService.CreateAsync(
                        BuildCreateInput(hotel.Id, roomType.Id, ratePlan.Id, checkIn, checkOut));
                });
                createEx.Code.ShouldBe("BookingHotel:CustomerOnlyBookingAllowed");
            }
        }
    }
}
