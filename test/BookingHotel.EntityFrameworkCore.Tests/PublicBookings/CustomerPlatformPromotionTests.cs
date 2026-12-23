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
using BookingHotel.PublicPromotions;
using BookingHotel.Rooms;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Security.Claims;
using Volo.Abp.Timing;
using Xunit;

namespace BookingHotel.EntityFrameworkCore.PublicBookings;

[Collection(BookingHotelTestConsts.CollectionDefinitionName)]
public class CustomerPlatformPromotionTests : BookingHotelEntityFrameworkCoreTestBase
{
    private readonly ICustomerPlatformPromotionAppService _dealsAppService;
    private readonly ICustomerBookingAppService _customerBookingAppService;
    private readonly IRepository<PlatformPromotion, Guid> _platformPromotionRepository;
    private readonly IRepository<CustomerClaimedPromotion, Guid> _claimedPromotionRepository;
    private readonly IRepository<Promotion, Guid> _hotelPromotionRepository;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<RoomType, Guid> _roomTypeRepository;
    private readonly IRepository<Room, Guid> _roomRepository;
    private readonly IRepository<RatePlan, Guid> _ratePlanRepository;
    private readonly IRepository<HotelRatePlan, Guid> _hotelRatePlanRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly ICurrentPrincipalAccessor _principalAccessor;
    private readonly IClock _clock;

    public CustomerPlatformPromotionTests()
    {
        _dealsAppService = GetRequiredService<ICustomerPlatformPromotionAppService>();
        _customerBookingAppService = GetRequiredService<ICustomerBookingAppService>();
        _platformPromotionRepository = GetRequiredService<IRepository<PlatformPromotion, Guid>>();
        _claimedPromotionRepository = GetRequiredService<IRepository<CustomerClaimedPromotion, Guid>>();
        _hotelPromotionRepository = GetRequiredService<IRepository<Promotion, Guid>>();
        _hotelRepository = GetRequiredService<IRepository<Hotel, Guid>>();
        _roomTypeRepository = GetRequiredService<IRepository<RoomType, Guid>>();
        _roomRepository = GetRequiredService<IRepository<Room, Guid>>();
        _ratePlanRepository = GetRequiredService<IRepository<RatePlan, Guid>>();
        _hotelRatePlanRepository = GetRequiredService<IRepository<HotelRatePlan, Guid>>();
        _bookingRepository = GetRequiredService<IRepository<Booking, Guid>>();
        _principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
        _clock = GetRequiredService<IClock>();
    }

    private IDisposable ActAsRole(Guid userId, params string[] roles)
    {
        var claims = new List<Claim>
        {
            new Claim(AbpClaimTypes.UserId, userId.ToString()),
            new Claim(AbpClaimTypes.UserName, $"user_{userId:N}"),
            new Claim(AbpClaimTypes.Email, $"user_{userId:N}@bookinghotel.vn")
        };
        foreach (var role in roles)
        {
            claims.Add(new Claim(AbpClaimTypes.Role, role));
        }

        return _principalAccessor.Change(new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth")));
    }

    private async Task<(Hotel Hotel, RoomType RoomType, RatePlan RatePlan)> SeedBookableHotelAsync(
        string suffix,
        decimal nightlyPrice = 1_000_000m)
    {
        var hotel = new Hotel(
            Guid.NewGuid(),
            $"Stack Hotel {suffix}",
            $"STH-{suffix}",
            "100 Bach Dang",
            "Da Nang",
            "02363999000",
            $"stack{suffix.ToLowerInvariant()}@hotel.vn",
            5,
            30,
            "Manager");
        await _hotelRepository.InsertAsync(hotel, autoSave: true);

        var roomType = new RoomType(Guid.NewGuid(), hotel.Id, $"Executive {suffix}", nightlyPrice);
        await _roomTypeRepository.InsertAsync(roomType, autoSave: true);

        var room = new Room(Guid.NewGuid(), hotel.Id, roomType.Id, $"801-{suffix}", 8);
        await _roomRepository.InsertAsync(room, autoSave: true);

        var ratePlan = new RatePlan(
            Guid.NewGuid(),
            $"Standard {suffix}",
            $"STD-{suffix}",
            isRefundable: true,
            cancellationCutoffHours: 24,
            includesBreakfast: true,
            defaultPriceAdjustmentPercent: 0m,
            description: "Standard flexible rate");
        await _ratePlanRepository.InsertAsync(ratePlan, autoSave: true);

        var link = new HotelRatePlan(
            Guid.NewGuid(),
            hotel.Id,
            roomType.Id,
            ratePlan.Id,
            customBasePrice: nightlyPrice,
            isActive: true);
        await _hotelRatePlanRepository.InsertAsync(link, autoSave: true);

        return (hotel, roomType, ratePlan);
    }

    [Fact]
    public async Task Should_Discover_Claim_Idempotent_Without_Incrementing_UsedCount_And_Manage_Wallet_Zero_IDOR()
    {
        var customerA = Guid.NewGuid();
        var customerB = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var today = _clock.Now.Date;

        var activeDeal = new PlatformPromotion(
            Guid.NewGuid(),
            "BH-CLAIM-OK",
            "Active Platform Deal",
            "10% off all stays",
            PromotionDiscountType.Percentage,
            10m,
            300_000m,
            today.AddDays(-1),
            today.AddDays(30),
            500_000m,
            1,
            50,
            2,
            isActive: true);

        var pausedDeal = new PlatformPromotion(
            Guid.NewGuid(),
            "BH-PAUSED-NO",
            "Paused Deal",
            null,
            PromotionDiscountType.FixedAmount,
            100_000m,
            null,
            today.AddDays(-1),
            today.AddDays(30),
            null,
            null,
            null,
            null,
            isActive: false);

        var softDeletedDeal = new PlatformPromotion(
            Guid.NewGuid(),
            "BH-SOFTDEL-W",
            "Will Be Soft Deleted After Claim",
            null,
            PromotionDiscountType.FixedAmount,
            50_000m,
            null,
            today.AddDays(-1),
            today.AddDays(30),
            null,
            null,
            null,
            null,
            isActive: true);

        await _platformPromotionRepository.InsertManyAsync(new[] { activeDeal, pausedDeal, softDeletedDeal }, autoSave: true);

        // 1. Public list hides paused deals
        var publicList = await _dealsAppService.GetPublicListAsync();
        publicList.ShouldContain(x => x.Code == "BH-CLAIM-OK");
        publicList.ShouldNotContain(x => x.Code == "BH-PAUSED-NO");

        // 2. Staff cannot claim into Customer wallet
        using (ActAsRole(staffId, BookingHotelRoleConsts.HotelManager))
        {
            var staffEx = await Should.ThrowAsync<BusinessException>(() => _dealsAppService.ClaimAsync(activeDeal.Id));
            staffEx.Code.ShouldBe("BookingHotel:CustomerOnlyDealsAction");
        }

        // 3. Customer A claims active deal & paused deal rejected
        using (ActAsRole(customerA, BookingHotelRoleConsts.Customer))
        {
            var claim1 = await _dealsAppService.ClaimAsync(activeDeal.Id);
            claim1.AlreadyClaimed.ShouldBeFalse();
            claim1.Code.ShouldBe("BH-CLAIM-OK");

            // Idempotent re-claim does not duplicate
            var claim2 = await _dealsAppService.ClaimAsync(activeDeal.Id);
            claim2.AlreadyClaimed.ShouldBeTrue();

            var claimCount = await WithUnitOfWorkAsync(() =>
                _claimedPromotionRepository.CountAsync(c =>
                    c.UserId == customerA && c.PlatformPromotionId == activeDeal.Id));
            claimCount.ShouldBe(1);

            // Q3 (A): Claiming MUST NOT increment PlatformPromotion.UsedCount
            var reloaded = await WithUnitOfWorkAsync(() => _platformPromotionRepository.GetAsync(activeDeal.Id));
            reloaded.UsedCount.ShouldBe(0);

            // Paused deal cannot be claimed
            var pausedEx = await Should.ThrowAsync<BusinessException>(() => _dealsAppService.ClaimAsync(pausedDeal.Id));
            pausedEx.Code.ShouldBe("BookingHotel:PlatformPromotionCannotClaim");

            // F2: Claim a deal, then Admin soft-deletes it -> Wallet must NOT crash and categorizes ExpiredOrExhausted
            await _dealsAppService.ClaimAsync(softDeletedDeal.Id);
            await WithUnitOfWorkAsync(async () =>
            {
                var toDelete = await _platformPromotionRepository.GetAsync(softDeletedDeal.Id);
                await _platformPromotionRepository.DeleteAsync(toDelete, autoSave: true);
            });

            var walletA = await _dealsAppService.GetMyWalletAsync();
            walletA.TotalCount.ShouldBe(2);
            walletA.AvailableCount.ShouldBe(1);
            walletA.ExpiredOrExhaustedCount.ShouldBe(1);
        }

        // 4. Zero IDOR: Customer B sees empty wallet
        using (ActAsRole(customerB, BookingHotelRoleConsts.Customer))
        {
            var walletB = await _dealsAppService.GetMyWalletAsync();
            walletB.TotalCount.ShouldBe(0);
            walletB.Items.ShouldBeEmpty();
        }
    }

    [Fact]
    public async Task Should_Enforce_Claim_Required_Q1B_Sequential_Stacking_Q2Custom_And_Refund_On_Cancel()
    {
        var customerId = Guid.NewGuid();
        var today = _clock.Now.Date;
        var checkIn = today.AddDays(2);
        var checkOut = today.AddDays(4); // 2 nights * 1,000,000 = 2,000,000 VND original price

        var (hotel, roomType, ratePlan) = await SeedBookableHotelAsync("Q2C", nightlyPrice: 1_000_000m);

        // Hotel Promotion: 20% off (on 2,000,000 -> -400,000, AfterHotel = 1,600,000)
        var hotelPromo = new Promotion(
            Guid.NewGuid(),
            null,
            hotel.Id,
            "HOTEL20",
            "Hotel 20% Off",
            null,
            PromotionDiscountType.Percentage,
            20m,
            null,
            today.AddDays(-1),
            today.AddDays(30),
            minOrderAmount: 2_000_000m,
            minNights: 2,
            maxUsageCount: 10,
            maxUsagePerCustomer: 2,
            scopeType: PromotionScopeType.AllRooms,
            targetIdsJson: null,
            isActive: true);
        await _hotelPromotionRepository.InsertAsync(hotelPromo, autoSave: true);

        // Platform Promotion: 10% off WITH MinOrderAmount = 2,000,000 (tests Q2 Custom: MinOrder checked on Original 2,000,000, discount calculated on AfterHotel 1,600,000 -> -160,000, Final = 1,440,000!)
        var platformPromo = new PlatformPromotion(
            Guid.NewGuid(),
            "BH10-STACK",
            "Platform 10% Stackable",
            null,
            PromotionDiscountType.Percentage,
            10m,
            null,
            today.AddDays(-1),
            today.AddDays(30),
            minOrderAmount: 2_000_000m,
            minNights: 1,
            maxUsageCount: 5,
            maxUsagePerCustomer: 1,
            isActive: true);
        await _platformPromotionRepository.InsertAsync(platformPromo, autoSave: true);

        // Large Fixed Platform Promo to test strict >= 10,000 VND stack rejection (no auto-clamping)
        var hugePlatformPromo = new PlatformPromotion(
            Guid.NewGuid(),
            "BH-HUGE-FIXED",
            "Huge Fixed Deal",
            null,
            PromotionDiscountType.FixedAmount,
            1_595_000m, // 1,600,000 - 1,595,000 = 5,000 < 10,000 -> MUST REJECT!
            null,
            today.AddDays(-1),
            today.AddDays(30),
            null,
            null,
            null,
            null,
            isActive: true);
        await _platformPromotionRepository.InsertAsync(hugePlatformPromo, autoSave: true);

        using (ActAsRole(customerId, BookingHotelRoleConsts.Customer))
        {
            // 1. Q1 (B): Applying unclaimed platform promo MUST fail with PlatformPromotionNotClaimed
            var unclaimedEx = await Should.ThrowAsync<BusinessException>(() =>
                _customerBookingAppService.PreviewPromotionAsync(new PreviewCustomerPromotionInput
                {
                    HotelId = hotel.Id,
                    RoomTypeId = roomType.Id,
                    RatePlanId = ratePlan.Id,
                    CheckInDate = checkIn,
                    CheckOutDate = checkOut,
                    Adults = 2,
                    Children = 0,
                    Rooms = 1,
                    PromotionCode = "HOTEL20",
                    PlatformPromotionCode = "BH10-STACK"
                }));
            unclaimedEx.Code.ShouldBe("BookingHotel:PlatformPromotionNotClaimed");

            // 2. Claim both platform promos into wallet
            await _dealsAppService.ClaimAsync(platformPromo.Id);
            await _dealsAppService.ClaimAsync(hugePlatformPromo.Id);

            // Prepare checkout shows claimed platform promotions
            var ctx = await _customerBookingAppService.PrepareAsync(new PrepareCustomerBookingInput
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
            ctx.ClaimedPlatformPromotions.ShouldContain(p => p.Code == "BH10-STACK" && p.IsEligible);

            // 3. Q2 Custom exact example: 2,000,000 -> -400,000 (1,600,000) -> -160,000 = 1,440,000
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
                PromotionCode = "HOTEL20",
                PlatformPromotionCode = "BH10-STACK"
            });

            preview.OriginalTotalAmount.ShouldBe(2_000_000m);
            preview.DiscountAmount.ShouldBe(400_000m);
            preview.AfterHotelAmount.ShouldBe(1_600_000m);
            preview.PlatformDiscountAmount.ShouldBe(160_000m);
            preview.TotalDiscountAmount.ShouldBe(560_000m);
            preview.FinalTotalAmount.ShouldBe(1_440_000m);

            // 4. Q2 Custom minimum payable check (< 10,000 VND -> strict reject, NO auto-clamping)
            var minStackEx = await Should.ThrowAsync<BusinessException>(() =>
                _customerBookingAppService.PreviewPromotionAsync(new PreviewCustomerPromotionInput
                {
                    HotelId = hotel.Id,
                    RoomTypeId = roomType.Id,
                    RatePlanId = ratePlan.Id,
                    CheckInDate = checkIn,
                    CheckOutDate = checkOut,
                    Adults = 2,
                    Children = 0,
                    Rooms = 1,
                    PromotionCode = "HOTEL20",
                    PlatformPromotionCode = "BH-HUGE-FIXED"
                }));
            minStackEx.Code.ShouldBe("BookingHotel:PromotionStackFinalAmountBelowMinimum");

            // 5. Create booking with both promos & test Idempotency (no double UsedCount increment)
            var idemKey = $"stack-idem-{Guid.NewGuid():N}";
            var createInput = new CreateCustomerBookingInput
            {
                IdempotencyKey = idemKey,
                HotelId = hotel.Id,
                RoomTypeId = roomType.Id,
                RatePlanId = ratePlan.Id,
                CheckInDate = checkIn,
                CheckOutDate = checkOut,
                Adults = 2,
                Children = 0,
                Rooms = 1,
                ExpectedTotalAmount = 1_440_000m,
                PromotionCode = "HOTEL20",
                PlatformPromotionCode = "BH10-STACK",
                Booker = new BookerInfoInput
                {
                    FullName = "Nguyen Van Stack",
                    Email = "stack@test.vn",
                    Phone = "0901234567"
                },
                AcceptedBookingTerms = true,
                AcceptedCancellationAndPaymentPolicy = true
            };

            var booking = await _customerBookingAppService.CreateAsync(createInput);
            booking.OriginalTotalAmount.ShouldBe(2_000_000m);
            booking.PromotionCode.ShouldBe("HOTEL20");
            booking.DiscountAmount.ShouldBe(400_000m);
            booking.PlatformPromotionCode.ShouldBe("BH10-STACK");
            booking.PlatformDiscountAmount.ShouldBe(160_000m);
            booking.TotalAmount.ShouldBe(1_440_000m);

            // Retry with same IdempotencyKey -> returns same booking, UsedCount remains 1
            var retryBooking = await _customerBookingAppService.CreateAsync(createInput);
            retryBooking.Id.ShouldBe(booking.Id);

            var hotelPromoAfter = await _hotelPromotionRepository.GetAsync(hotelPromo.Id);
            var platformPromoAfter = await _platformPromotionRepository.GetAsync(platformPromo.Id);
            hotelPromoAfter.UsedCount.ShouldBe(1);
            platformPromoAfter.UsedCount.ShouldBe(1);

            // Wallet reflects BH10-STACK is now Used (MaxUsagePerCustomer = 1)
            var walletUsed = await _dealsAppService.GetMyWalletAsync(CustomerWalletVoucherStatus.Used);
            walletUsed.Items.ShouldContain(x => x.Code == "BH10-STACK");

            // 6. Cancel booking -> refunds BOTH Hotel Promotion & Platform Promotion UsedCount back to 0!
            await _customerBookingAppService.CancelAsync(booking.Id, new CancelCustomerBookingInput
            {
                Reason = "Change of travel plans"
            });

            var hotelPromoRefunded = await _hotelPromotionRepository.GetAsync(hotelPromo.Id);
            var platformPromoRefunded = await _platformPromotionRepository.GetAsync(platformPromo.Id);
            hotelPromoRefunded.UsedCount.ShouldBe(0);
            platformPromoRefunded.UsedCount.ShouldBe(0);

            // Wallet restores BH10-STACK back to Available!
            var walletRestored = await _dealsAppService.GetMyWalletAsync(CustomerWalletVoucherStatus.Available);
            walletRestored.Items.ShouldContain(x => x.Code == "BH10-STACK");
        }
    }
}
