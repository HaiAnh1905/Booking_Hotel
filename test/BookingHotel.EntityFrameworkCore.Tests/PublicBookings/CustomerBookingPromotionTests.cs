using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.Promotions;
using BookingHotel.PublicBookings;
using BookingHotel.PublicBookings.Dtos;
using BookingHotel.Rooms;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Security.Claims;
using Volo.Abp.Timing;
using Xunit;

namespace BookingHotel.EntityFrameworkCore.PublicBookings;

[Collection(BookingHotelTestConsts.CollectionDefinitionName)]
public class CustomerBookingPromotionTests : BookingHotelEntityFrameworkCoreTestBase
{
    private readonly ICustomerBookingAppService _customerBookingAppService;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<RoomType, Guid> _roomTypeRepository;
    private readonly IRepository<Room, Guid> _roomRepository;
    private readonly IRepository<RatePlan, Guid> _ratePlanRepository;
    private readonly IRepository<HotelRatePlan, Guid> _hotelRatePlanRepository;
    private readonly IRepository<Promotion, Guid> _promotionRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly ICurrentPrincipalAccessor _principalAccessor;
    private readonly IClock _clock;

    public CustomerBookingPromotionTests()
    {
        _customerBookingAppService = GetRequiredService<ICustomerBookingAppService>();
        _hotelRepository = GetRequiredService<IRepository<Hotel, Guid>>();
        _roomTypeRepository = GetRequiredService<IRepository<RoomType, Guid>>();
        _roomRepository = GetRequiredService<IRepository<Room, Guid>>();
        _ratePlanRepository = GetRequiredService<IRepository<RatePlan, Guid>>();
        _hotelRatePlanRepository = GetRequiredService<IRepository<HotelRatePlan, Guid>>();
        _promotionRepository = GetRequiredService<IRepository<Promotion, Guid>>();
        _bookingRepository = GetRequiredService<IRepository<Booking, Guid>>();
        _principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
        _clock = GetRequiredService<IClock>();
    }

    private IDisposable ActAsCustomer(Guid? userId = null)
    {
        var uid = userId ?? Guid.NewGuid();
        var claims = new List<Claim>
        {
            new Claim(AbpClaimTypes.UserId, uid.ToString()),
            new Claim(AbpClaimTypes.UserName, $"cust_{uid:N}"),
            new Claim(AbpClaimTypes.Email, $"cust_{uid:N}@example.com"),
            new Claim(AbpClaimTypes.Role, BookingHotelRoleConsts.Customer)
        };
        return _principalAccessor.Change(new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth")));
    }

    private async Task<(Hotel Hotel, RoomType RoomType, RatePlan RatePlan)> SeedHotelAsync(decimal nightlyPrice = 1_000_000m, int roomCount = 5)
    {
        var hotelId = Guid.NewGuid();
        var hotel = new Hotel(
            hotelId,
            "Promo Checkout Resort",
            "PCR-" + hotelId.ToString("N")[..4].ToUpperInvariant(),
            "10 Vo Nguyen Giap",
            "Da Nang",
            "0236999888",
            "pcr@hotel.vn",
            5,
            roomCount,
            "Manager");
        await _hotelRepository.InsertAsync(hotel, autoSave: true);

        var roomType = new RoomType(Guid.NewGuid(), hotelId, "Ocean Deluxe", nightlyPrice);
        await _roomTypeRepository.InsertAsync(roomType, autoSave: true);

        for (var i = 1; i <= roomCount; i++)
        {
            await _roomRepository.InsertAsync(
                new Room(Guid.NewGuid(), hotelId, roomType.Id, $"{200 + i}", 2),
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
        await _ratePlanRepository.InsertAsync(ratePlan, autoSave: true);

        await _hotelRatePlanRepository.InsertAsync(
            new HotelRatePlan(Guid.NewGuid(), hotelId, roomType.Id, ratePlan.Id, isActive: true),
            autoSave: true);

        return (hotel, roomType, ratePlan);
    }

    [Fact]
    public async Task Should_List_Available_Preview_Apply_Atomically_Respect_Idempotency_And_Release_On_Cancel()
    {
        var (hotel, roomType, ratePlan) = await SeedHotelAsync(nightlyPrice: 1_000_000m, roomCount: 4);
        var today = _clock.Now.Date;
        var checkIn = today.AddDays(5);
        var checkOut = checkIn.AddDays(2); // 2 nights => 2,000,000 VND

        // Seed 2 promotions: 15% capped at 250,000 (saves 250k) and Fixed 100,000 (saves 100k)
        var capPromo = new Promotion(
            Guid.NewGuid(),
            hotel.TenantId,
            hotel.Id,
            "CAP15",
            "15% Off (Max 250k)",
            null,
            PromotionDiscountType.Percentage,
            15m,
            maxDiscountAmount: 250_000m,
            startDate: today.AddDays(-1),
            endDate: today.AddDays(30),
            minOrderAmount: 1_500_000m,
            minNights: 2,
            maxUsageCount: 1,
            maxUsagePerCustomer: 1,
            scopeType: PromotionScopeType.AllRooms,
            targetIdsJson: null,
            isActive: true);
        await _promotionRepository.InsertAsync(capPromo, autoSave: true);

        var fixedPromo = new Promotion(
            Guid.NewGuid(),
            hotel.TenantId,
            hotel.Id,
            "FIX100K",
            "100k Instant Off",
            null,
            PromotionDiscountType.FixedAmount,
            100_000m,
            maxDiscountAmount: null,
            startDate: today.AddDays(-1),
            endDate: today.AddDays(30),
            minOrderAmount: null,
            minNights: null,
            maxUsageCount: null,
            maxUsagePerCustomer: null,
            scopeType: PromotionScopeType.AllRooms,
            targetIdsJson: null,
            isActive: true);
        await _promotionRepository.InsertAsync(fixedPromo, autoSave: true);

        var customerId = Guid.NewGuid();
        using (ActAsCustomer(customerId))
        {
            // Q1: PrepareAsync returns available promotions sorted by highest savings
            var prep = await _customerBookingAppService.PrepareAsync(new PrepareCustomerBookingInput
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
            prep.AvailablePromotions.Count.ShouldBe(2);
            prep.AvailablePromotions[0].Code.ShouldBe("CAP15");
            prep.AvailablePromotions[0].EstimatedDiscountAmount.ShouldBe(250_000m);
            prep.AvailablePromotions[1].Code.ShouldBe("FIX100K");

            // Preview promotion
            var preview = await _customerBookingAppService.PreviewPromotionAsync(new PreviewCustomerPromotionInput
            {
                HotelId = hotel.Id,
                RoomTypeId = roomType.Id,
                RatePlanId = ratePlan.Id,
                CheckInDate = checkIn,
                CheckOutDate = checkOut,
                Adults = 2,
                Children = 0,
                Rooms = 1,
                PromotionCode = " cap15 "
            });
            preview.OriginalTotalAmount.ShouldBe(2_000_000m);
            preview.DiscountAmount.ShouldBe(250_000m);
            preview.FinalTotalAmount.ShouldBe(1_750_000m);

            // Create booking with promo code
            var idempKey = "PROMO-IDEMP-" + Guid.NewGuid().ToString("N")[..8];
            var created = await _customerBookingAppService.CreateAsync(new CreateCustomerBookingInput
            {
                IdempotencyKey = idempKey,
                HotelId = hotel.Id,
                RoomTypeId = roomType.Id,
                RatePlanId = ratePlan.Id,
                CheckInDate = checkIn,
                CheckOutDate = checkOut,
                Adults = 2,
                Children = 0,
                Rooms = 1,
                ExpectedTotalAmount = 1_750_000m,
                PromotionCode = "CAP15",
                Booker = new BookerInfoInput
                {
                    FullName = "Nguyen Van Khach",
                    Email = "khach@example.com",
                    Phone = "0909123456"
                },
                AcceptedBookingTerms = true,
                AcceptedCancellationAndPaymentPolicy = true
            });

            created.PromotionCode.ShouldBe("CAP15");
            created.OriginalTotalAmount.ShouldBe(2_000_000m);
            created.DiscountAmount.ShouldBe(250_000m);
            created.TotalAmount.ShouldBe(1_750_000m);

            // Idempotency replay must NOT increment UsedCount twice
            var replayed = await _customerBookingAppService.CreateAsync(new CreateCustomerBookingInput
            {
                IdempotencyKey = idempKey,
                HotelId = hotel.Id,
                RoomTypeId = roomType.Id,
                RatePlanId = ratePlan.Id,
                CheckInDate = checkIn,
                CheckOutDate = checkOut,
                Adults = 2,
                Children = 0,
                Rooms = 1,
                ExpectedTotalAmount = 1_750_000m,
                PromotionCode = "CAP15",
                Booker = new BookerInfoInput
                {
                    FullName = "Nguyen Van Khach",
                    Email = "khach@example.com",
                    Phone = "0909123456"
                },
                AcceptedBookingTerms = true,
                AcceptedCancellationAndPaymentPolicy = true
            });
            replayed.Id.ShouldBe(created.Id);

            var promoAfterCreate = await WithUnitOfWorkAsync(() => _promotionRepository.GetAsync(capPromo.Id));
            promoAfterCreate.UsedCount.ShouldBe(1);

            // Now exhausted (MaxUsageCount = 1) -> preview must throw PromotionExhausted
            var exhaustedEx = await Should.ThrowAsync<BusinessException>(async () =>
            {
                await _customerBookingAppService.PreviewPromotionAsync(new PreviewCustomerPromotionInput
                {
                    HotelId = hotel.Id,
                    RoomTypeId = roomType.Id,
                    RatePlanId = ratePlan.Id,
                    CheckInDate = checkIn,
                    CheckOutDate = checkOut,
                    Adults = 2,
                    Children = 0,
                    Rooms = 1,
                    PromotionCode = "CAP15"
                });
            });
            exhaustedEx.Code.ShouldBe("BookingHotel:PromotionExhausted");

            // Q2: Cancel booking -> releases UsedCount back to 0 and frees customer quota!
            await _customerBookingAppService.CancelAsync(created.Id, new CancelCustomerBookingInput
            {
                Reason = "Need to change dates"
            });

            var promoAfterCancel = await WithUnitOfWorkAsync(() => _promotionRepository.GetAsync(capPromo.Id));
            promoAfterCancel.UsedCount.ShouldBe(0);

            // Customer can now preview & use CAP15 again
            var rePreview = await _customerBookingAppService.PreviewPromotionAsync(new PreviewCustomerPromotionInput
            {
                HotelId = hotel.Id,
                RoomTypeId = roomType.Id,
                RatePlanId = ratePlan.Id,
                CheckInDate = checkIn,
                CheckOutDate = checkOut,
                Adults = 2,
                Children = 0,
                Rooms = 1,
                PromotionCode = "CAP15"
            });
            rePreview.DiscountAmount.ShouldBe(250_000m);
        }
    }

    [Fact]
    public async Task Should_Reject_Invalid_Conditions_And_Q3_MinPayableAmount_10000_Vnd()
    {
        var (hotel, roomType, ratePlan) = await SeedHotelAsync(nightlyPrice: 500_000m, roomCount: 3);
        var today = _clock.Now.Date;
        var checkIn = today.AddDays(4);
        var checkOut = checkIn.AddDays(1); // 1 night => 500,000 VND

        // Q3: Fixed discount 495,000 -> final 5,000 < 10,000 VND minimum
        var tooBigPromo = new Promotion(
            Guid.NewGuid(),
            hotel.TenantId,
            hotel.Id,
            "TOOBIG",
            "Too Big Fixed Discount",
            null,
            PromotionDiscountType.FixedAmount,
            495_000m,
            null,
            today.AddDays(-1),
            today.AddDays(10),
            null,
            null,
            null,
            null,
            PromotionScopeType.AllRooms,
            null,
            isActive: true);
        await _promotionRepository.InsertAsync(tooBigPromo, autoSave: true);

        // MinNights = 3
        var minNightsPromo = new Promotion(
            Guid.NewGuid(),
            hotel.TenantId,
            hotel.Id,
            "STAY3",
            "Min 3 Nights",
            null,
            PromotionDiscountType.Percentage,
            10m,
            null,
            today.AddDays(-1),
            today.AddDays(10),
            null,
            minNights: 3,
            null,
            null,
            PromotionScopeType.AllRooms,
            null,
            isActive: true);
        await _promotionRepository.InsertAsync(minNightsPromo, autoSave: true);

        // Paused promo
        var pausedPromo = new Promotion(
            Guid.NewGuid(),
            hotel.TenantId,
            hotel.Id,
            "PAUSED10",
            "Paused Promo",
            null,
            PromotionDiscountType.Percentage,
            10m,
            null,
            today.AddDays(-1),
            today.AddDays(10),
            null,
            null,
            null,
            null,
            PromotionScopeType.AllRooms,
            null,
            isActive: false);
        await _promotionRepository.InsertAsync(pausedPromo, autoSave: true);

        using (ActAsCustomer())
        {
            var q3Ex = await Should.ThrowAsync<BusinessException>(() =>
                _customerBookingAppService.PreviewPromotionAsync(new PreviewCustomerPromotionInput
                {
                    HotelId = hotel.Id,
                    RoomTypeId = roomType.Id,
                    RatePlanId = ratePlan.Id,
                    CheckInDate = checkIn,
                    CheckOutDate = checkOut,
                    Adults = 2,
                    Rooms = 1,
                    PromotionCode = "TOOBIG"
                }));
            q3Ex.Code.ShouldBe("BookingHotel:PromotionFinalAmountBelowMinimum");

            var nightsEx = await Should.ThrowAsync<BusinessException>(() =>
                _customerBookingAppService.PreviewPromotionAsync(new PreviewCustomerPromotionInput
                {
                    HotelId = hotel.Id,
                    RoomTypeId = roomType.Id,
                    RatePlanId = ratePlan.Id,
                    CheckInDate = checkIn,
                    CheckOutDate = checkOut,
                    Adults = 2,
                    Rooms = 1,
                    PromotionCode = "STAY3"
                }));
            nightsEx.Code.ShouldBe("BookingHotel:PromotionMinNightsNotMet");

            var pausedEx = await Should.ThrowAsync<BusinessException>(() =>
                _customerBookingAppService.PreviewPromotionAsync(new PreviewCustomerPromotionInput
                {
                    HotelId = hotel.Id,
                    RoomTypeId = roomType.Id,
                    RatePlanId = ratePlan.Id,
                    CheckInDate = checkIn,
                    CheckOutDate = checkOut,
                    Adults = 2,
                    Rooms = 1,
                    PromotionCode = "PAUSED10"
                }));
            pausedEx.Code.ShouldBe("BookingHotel:PromotionNotActive");
        }
    }

    [Fact]
    public async Task Should_Apply_Future_Holiday_Promo_When_Booking_In_Advance_For_Matching_Stay_Dates()
    {
        var (hotel, roomType, ratePlan) = await SeedHotelAsync(nightlyPrice: 1_000_000m, roomCount: 3);
        var today = _clock.Now.Date;
        var holidayStart = today.AddDays(3);
        var holidayEnd = today.AddDays(4);

        // Holiday promo starting 3 days from today (like CRISTMAS26 on 24/12 when booked on 21/12)
        var holidayPromo = new Promotion(
            Guid.NewGuid(),
            hotel.TenantId,
            hotel.Id,
            "XMAS26",
            "Christmas 2026",
            null,
            PromotionDiscountType.FixedAmount,
            400_000m,
            null,
            holidayStart,
            holidayEnd,
            null,
            null,
            null,
            null,
            PromotionScopeType.AllRooms,
            null,
            isActive: true);
        await _promotionRepository.InsertAsync(holidayPromo, autoSave: true);

        using (ActAsCustomer())
        {
            // 1. Booking today for stay on holidayStart -> MUST BE ELIGIBLE!
            var prepHoliday = await _customerBookingAppService.PrepareAsync(new PrepareCustomerBookingInput
            {
                HotelId = hotel.Id,
                RoomTypeId = roomType.Id,
                RatePlanId = ratePlan.Id,
                CheckInDate = holidayStart,
                CheckOutDate = holidayStart.AddDays(1),
                Adults = 2,
                Rooms = 1
            });
            var xmasItem = prepHoliday.AvailablePromotions.Single(p => p.Code == "XMAS26");
            xmasItem.IsEligible.ShouldBeTrue();
            xmasItem.EstimatedDiscountAmount.ShouldBe(400_000m);

            var preview = await _customerBookingAppService.PreviewPromotionAsync(new PreviewCustomerPromotionInput
            {
                HotelId = hotel.Id,
                RoomTypeId = roomType.Id,
                RatePlanId = ratePlan.Id,
                CheckInDate = holidayStart,
                CheckOutDate = holidayStart.AddDays(1),
                Adults = 2,
                Rooms = 1,
                PromotionCode = "XMAS26"
            });
            preview.DiscountAmount.ShouldBe(400_000m);
            preview.FinalTotalAmount.ShouldBe(600_000m);

            // 2. Booking stay BEFORE holidayStart (today -> tomorrow) -> PromotionNotStarted
            var earlyEx = await Should.ThrowAsync<BusinessException>(() =>
                _customerBookingAppService.PreviewPromotionAsync(new PreviewCustomerPromotionInput
                {
                    HotelId = hotel.Id,
                    RoomTypeId = roomType.Id,
                    RatePlanId = ratePlan.Id,
                    CheckInDate = today,
                    CheckOutDate = today.AddDays(1),
                    Adults = 2,
                    Rooms = 1,
                    PromotionCode = "XMAS26"
                }));
            earlyEx.Code.ShouldBe("BookingHotel:PromotionNotStarted");

            // 3. Booking stay AFTER holidayEnd (holidayEnd + 2) -> PromotionStayDateOutOfRange
            var lateEx = await Should.ThrowAsync<BusinessException>(() =>
                _customerBookingAppService.PreviewPromotionAsync(new PreviewCustomerPromotionInput
                {
                    HotelId = hotel.Id,
                    RoomTypeId = roomType.Id,
                    RatePlanId = ratePlan.Id,
                    CheckInDate = holidayEnd.AddDays(2),
                    CheckOutDate = holidayEnd.AddDays(3),
                    Adults = 2,
                    Rooms = 1,
                    PromotionCode = "XMAS26"
                }));
            lateEx.Code.ShouldBe("BookingHotel:PromotionStayDateOutOfRange");
        }
    }
}
