using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Hotels;
using BookingHotel.PublicHotels;
using BookingHotel.PublicHotels.Dtos;
using BookingHotel.Reviews;
using BookingHotel.Rooms;
using Shouldly;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Xunit;

namespace BookingHotel.EntityFrameworkCore.PublicHotels;

[Collection(BookingHotelTestConsts.CollectionDefinitionName)]
public class PublicHotelListingRedesignTests : BookingHotelEntityFrameworkCoreTestBase
{
    private readonly IPublicHotelAppService _publicHotelAppService;
    private readonly ICustomerFavoriteHotelAppService _favoriteHotelAppService;
    private readonly IdentityUserManager _userManager;
    private readonly ICurrentPrincipalAccessor _principalAccessor;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<HotelImage, Guid> _hotelImageRepository;
    private readonly IRepository<RoomType, Guid> _roomTypeRepository;
    private readonly IRepository<Room, Guid> _roomRepository;
    private readonly IRepository<RatePlan, Guid> _ratePlanRepository;
    private readonly IRepository<HotelRatePlan, Guid> _hotelRatePlanRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<Review, Guid> _reviewRepository;

    public PublicHotelListingRedesignTests()
    {
        _publicHotelAppService = GetRequiredService<IPublicHotelAppService>();
        _favoriteHotelAppService = GetRequiredService<ICustomerFavoriteHotelAppService>();
        _userManager = GetRequiredService<IdentityUserManager>();
        _principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
        _hotelRepository = GetRequiredService<IRepository<Hotel, Guid>>();
        _hotelImageRepository = GetRequiredService<IRepository<HotelImage, Guid>>();
        _roomTypeRepository = GetRequiredService<IRepository<RoomType, Guid>>();
        _roomRepository = GetRequiredService<IRepository<Room, Guid>>();
        _ratePlanRepository = GetRequiredService<IRepository<RatePlan, Guid>>();
        _hotelRatePlanRepository = GetRequiredService<IRepository<HotelRatePlan, Guid>>();
        _bookingRepository = GetRequiredService<IRepository<Booking, Guid>>();
        _reviewRepository = GetRequiredService<IRepository<Review, Guid>>();
    }

    private IDisposable ActAsUser(IdentityUser user, params string[] roles)
    {
        var claims = new List<Claim>
        {
            new Claim(AbpClaimTypes.UserId, user.Id.ToString()),
            new Claim(AbpClaimTypes.UserName, user.UserName ?? string.Empty),
            new Claim(AbpClaimTypes.Email, user.Email ?? string.Empty)
        };
        foreach (var role in roles)
        {
            claims.Add(new Claim(AbpClaimTypes.Role, role));
        }

        return _principalAccessor.Change(new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth")));
    }

    [Fact]
    public async Task GetListAsync_Should_Return_TransparentPricing_RoomPreviews_Amenities_RealReviews_And_Filters()
    {
        var tag = $"RM36_{Guid.NewGuid():N}"[..12];

        // Hotel 1: 5-star with 6 amenities, 2 photos, 2 room types, refundable + breakfast + payAtHotel, 1 real review
        var hotel1 = new Hotel(
            Guid.NewGuid(),
            $"{tag} Luxury Bay",
            $"{tag}1",
            "10 Vo Nguyen Giap",
            "Thành phố Đà Nẵng",
            "0901112222",
            "h1@example.com",
            5,
            50,
            "Admin");
        hotel1.SetProperty("AmenitiesJson", JsonSerializer.Serialize(new[]
        {
            "HighSpeedWifi", "InfinityPool", "SpaMassage", "FitnessGym", "FreeParking", "Restaurant"
        }));
        await _hotelRepository.InsertAsync(hotel1, autoSave: true);

        await _hotelImageRepository.InsertAsync(new HotelImage(Guid.NewGuid(), hotel1.Id, "/img/h1-1.jpg", "pub-h1-1", "Main", true, 1), autoSave: true);
        await _hotelImageRepository.InsertAsync(new HotelImage(Guid.NewGuid(), hotel1.Id, "/img/h1-2.jpg", "pub-h1-2", "Pool", false, 2), autoSave: true);

        var rtDeluxe = new RoomType(Guid.NewGuid(), hotel1.Id, "Deluxe Ocean", 1_500_000m, 2, 3, 38);
        var rtSuite = new RoomType(Guid.NewGuid(), hotel1.Id, "Executive Suite", 3_000_000m, 2, 4, 65);
        await _roomTypeRepository.InsertAsync(rtDeluxe, autoSave: true);
        await _roomTypeRepository.InsertAsync(rtSuite, autoSave: true);

        await _roomRepository.InsertAsync(new Room(Guid.NewGuid(), hotel1.Id, rtDeluxe.Id, "101", 1) { BedType = "1 Giường King" }, autoSave: true);
        await _roomRepository.InsertAsync(new Room(Guid.NewGuid(), hotel1.Id, rtSuite.Id, "201", 2) { BedType = "2 Giường Queen" }, autoSave: true);

        var rpFlex = new RatePlan(Guid.NewGuid(), "Flexible Breakfast", $"FLEX_{tag}", "Flexible with breakfast", true, true, 24, 0m);
        await _ratePlanRepository.InsertAsync(rpFlex, autoSave: true);

        await _hotelRatePlanRepository.InsertAsync(new HotelRatePlan(Guid.NewGuid(), hotel1.Id, rtDeluxe.Id, rpFlex.Id, isActive: true, customBasePrice: 1_500_000m), autoSave: true);
        await _hotelRatePlanRepository.InsertAsync(new HotelRatePlan(Guid.NewGuid(), hotel1.Id, rtSuite.Id, rpFlex.Id, isActive: true, customBasePrice: 3_000_000m), autoSave: true);

        var guest = new IdentityUser(Guid.NewGuid(), $"{tag.ToLowerInvariant()}@example.com", $"{tag.ToLowerInvariant()}@example.com")
        {
            Name = "Minh",
            Surname = "Tran"
        };
        await _userManager.CreateAsync(guest, "Guest@12345");

        var booking = new Booking(
            Guid.NewGuid(), hotel1.Id, $"BK-{tag}", "Tran Minh", "0905556666", guest.Email,
            DateTime.UtcNow.Date.AddDays(-5), DateTime.UtcNow.Date.AddDays(-3), 3_000_000m)
        {
            GuestId = guest.Id,
            BookingStatus = BookingStatus.Completed
        };
        await _bookingRepository.InsertAsync(booking, autoSave: true);

        await _reviewRepository.InsertAsync(
            new Review(Guid.NewGuid(), hotel1.Id, guest.Id, booking.Id, 5, 5, 4, 5, "Khách sạn rất đẹp và dịch vụ xuất sắc!"),
            autoSave: true);

        // Hotel 2: 3-star with 2 amenities, non-refundable, no breakfast, 0 reviews
        var hotel2 = new Hotel(
            Guid.NewGuid(),
            $"{tag} City Stay",
            $"{tag}2",
            "20 Tran Phu",
            "Thành phố Đà Nẵng",
            "0903334444",
            "h2@example.com",
            3,
            20,
            "Admin");
        hotel2.SetProperty("AmenitiesJson", JsonSerializer.Serialize(new[] { "HighSpeedWifi", "FreeParking" }));
        await _hotelRepository.InsertAsync(hotel2, autoSave: true);

        var rtStd = new RoomType(Guid.NewGuid(), hotel2.Id, "Standard Room", 800_000m, 2, 2, 22);
        await _roomTypeRepository.InsertAsync(rtStd, autoSave: true);
        await _roomRepository.InsertAsync(new Room(Guid.NewGuid(), hotel2.Id, rtStd.Id, "301", 3) { BedType = "2 Giường đơn" }, autoSave: true);

        var rpNonRef = new RatePlan(Guid.NewGuid(), "Non Refundable Saver", $"NRS_{tag}", "Non refundable", false, false, 0, 0m);
        await _ratePlanRepository.InsertAsync(rpNonRef, autoSave: true);
        await _hotelRatePlanRepository.InsertAsync(new HotelRatePlan(Guid.NewGuid(), hotel2.Id, rtStd.Id, rpNonRef.Id, isActive: true, customBasePrice: 800_000m), autoSave: true);

        // Hotel 3: Operating hotel with ZERO rooms -> must be hidden from public listing
        var hotelNoRooms = new Hotel(
            Guid.NewGuid(),
            $"{tag} Empty No Rooms",
            $"{tag}3",
            "30 Le Loi",
            "Thành phố Đà Nẵng",
            "0904445555",
            "h3@example.com",
            4,
            0,
            "Admin");
        await _hotelRepository.InsertAsync(hotelNoRooms, autoSave: true);

        // Hotel 4: Operating hotel whose only room is OutOfService (not active) -> must be hidden from public listing
        var hotelInactiveRooms = new Hotel(
            Guid.NewGuid(),
            $"{tag} All Rooms Maintenance",
            $"{tag}4",
            "40 Le Loi",
            "Thành phố Đà Nẵng",
            "0905556666",
            "h4@example.com",
            4,
            1,
            "Admin");
        await _hotelRepository.InsertAsync(hotelInactiveRooms, autoSave: true);
        var rtMaint = new RoomType(Guid.NewGuid(), hotelInactiveRooms.Id, "Maint Room", 900_000m, 2, 2, 25);
        await _roomTypeRepository.InsertAsync(rtMaint, autoSave: true);
        await _roomRepository.InsertAsync(
            new Room(Guid.NewGuid(), hotelInactiveRooms.Id, rtMaint.Id, "401", 4, operationalStatus: RoomOperationalStatus.OutOfService),
            autoSave: true);

        // Hotel 5: Operating hotel with active room BUT no active HotelRatePlan linked -> must also be hidden
        var hotelNoRatePlan = new Hotel(
            Guid.NewGuid(),
            $"{tag} Unpriced Active Room",
            $"{tag}5",
            "50 Le Loi",
            "Thành phố Đà Nẵng",
            "0906667777",
            "h5@example.com",
            3,
            1,
            "Admin");
        await _hotelRepository.InsertAsync(hotelNoRatePlan, autoSave: true);
        var rtUnpriced = new RoomType(Guid.NewGuid(), hotelNoRatePlan.Id, "Unpriced Room", 700_000m, 2, 2, 20);
        await _roomTypeRepository.InsertAsync(rtUnpriced, autoSave: true);
        await _roomRepository.InsertAsync(
            new Room(Guid.NewGuid(), hotelNoRatePlan.Id, rtUnpriced.Id, "501", 5),
            autoSave: true);

        var checkIn = DateTime.UtcNow.Date.AddDays(5);
        var checkOut = checkIn.AddDays(2);

        // 1. Unfiltered query scoped by tag keyword
        var allRes = await _publicHotelAppService.GetListAsync(new GetPublicHotelsInput
        {
            Keyword = tag,
            CheckInDate = checkIn,
            CheckOutDate = checkOut,
            Guests = 2,
            Rooms = 1,
            SortBy = PublicHotelSortBy.ReviewScoreDesc
        });

        allRes.TotalCount.ShouldBe(2);
        allRes.StarFacetCounts[5].ShouldBe(1);
        allRes.StarFacetCounts[3].ShouldBe(1);
        allRes.AvailableAmenities.ShouldContain("InfinityPool");

        // ReviewScoreDesc puts Hotel 1 (real 4.8 review) before Hotel 2 (0 reviews)
        var first = allRes.Items[0];
        first.Id.ShouldBe(hotel1.Id);
        first.Amenities.Count.ShouldBe(6); // Not truncated to 5
        first.PhotoCount.ShouldBe(2);
        first.CheapestRoomTypeName.ShouldBe("Deluxe Ocean");
        first.StartingNightlyPrice.ShouldBe(1_500_000m);
        first.StartingTotalStayPrice.ShouldBe(3_000_000m);
        first.IsTaxAndFeeIncluded.ShouldBeTrue();
        first.HasFreeCancellation.ShouldBeTrue();
        first.HasBreakfastIncluded.ShouldBeTrue();
        first.HasPayAtHotel.ShouldBeTrue();
        first.ReviewCount.ShouldBe(1);
        first.ReviewScore.ShouldBe(4.8);
        first.RoomPreviews.Count.ShouldBe(2);
        first.RoomPreviews[0].RoomTypeName.ShouldBe("Deluxe Ocean");
        first.RoomPreviews[0].BedTypeSummary.ShouldBe("1 Giường King");

        var second = allRes.Items[1];
        second.Id.ShouldBe(hotel2.Id);
        second.ReviewCount.ShouldBe(0);
        second.ReviewScore.ShouldBeNull();
        second.HasFreeCancellation.ShouldBeFalse();
        second.HasBreakfastIncluded.ShouldBeFalse();

        // 2. Filter by Amenities + FreeCancellationOnly + BreakfastIncludedOnly
        var filteredRes = await _publicHotelAppService.GetListAsync(new GetPublicHotelsInput
        {
            Keyword = tag,
            CheckInDate = checkIn,
            CheckOutDate = checkOut,
            Amenities = new List<string> { "InfinityPool", "SpaMassage" },
            FreeCancellationOnly = true,
            BreakfastIncludedOnly = true
        });
        filteredRes.TotalCount.ShouldBe(1);
        filteredRes.Items.Single().Id.ShouldBe(hotel1.Id);

        // 3. Filter by StarRatings multi-select
        var star3Res = await _publicHotelAppService.GetListAsync(new GetPublicHotelsInput
        {
            Keyword = tag,
            StarRatings = new List<int> { 3 }
        });
        star3Res.TotalCount.ShouldBe(1);
        star3Res.Items.Single().Id.ShouldBe(hotel2.Id);

        // 4. Filter by HotelIds (Wishlist mode)
        var wishlistRes = await _publicHotelAppService.GetListAsync(new GetPublicHotelsInput
        {
            HotelIds = new List<Guid> { hotel2.Id }
        });
        wishlistRes.TotalCount.ShouldBe(1);
        wishlistRes.Items.Single().Id.ShouldBe(hotel2.Id);
    }

    [Fact]
    public async Task CustomerFavoriteHotelAppService_Should_Add_Sync_Remove_And_Enforce_UserIsolation()
    {
        var userA = new IdentityUser(Guid.NewGuid(), "wish.a@example.com", "wish.a@example.com");
        var userB = new IdentityUser(Guid.NewGuid(), "wish.b@example.com", "wish.b@example.com");
        await _userManager.CreateAsync(userA, "Wish@12345");
        await _userManager.CreateAsync(userB, "Wish@12345");

        var hotel1 = await _hotelRepository.InsertAsync(
            new Hotel(Guid.NewGuid(), "Wish Hotel 1", "WH01", "1 Le Loi", "Da Nang", "0901000111", "w1@h.com", 4, 20, "Admin"),
            autoSave: true);
        var hotel2 = await _hotelRepository.InsertAsync(
            new Hotel(Guid.NewGuid(), "Wish Hotel 2", "WH02", "2 Le Loi", "Ha Noi", "0901000222", "w2@h.com", 5, 30, "Admin"),
            autoSave: true);

        using (ActAsUser(userA, "Customer"))
        {
            // Idempotent add
            await _favoriteHotelAppService.AddAsync(hotel1.Id);
            await _favoriteHotelAppService.AddAsync(hotel1.Id);

            var listAfterAdd = await _favoriteHotelAppService.GetFavoriteHotelIdsAsync();
            listAfterAdd.Count.ShouldBe(1);
            listAfterAdd.ShouldContain(hotel1.Id);

            // Sync merges hotel2 without duplicating hotel1
            var merged = await _favoriteHotelAppService.SyncAsync(new SyncFavoriteHotelsInputDto
            {
                HotelIds = new List<Guid> { hotel1.Id, hotel2.Id, Guid.NewGuid() }
            });
            merged.Count.ShouldBe(2);
            merged.ShouldContain(hotel1.Id);
            merged.ShouldContain(hotel2.Id);

            // Remove hotel1
            await _favoriteHotelAppService.RemoveAsync(hotel1.Id);
            var afterRemove = await _favoriteHotelAppService.GetFavoriteHotelIdsAsync();
            afterRemove.Count.ShouldBe(1);
            afterRemove.ShouldContain(hotel2.Id);
        }

        // User B must be completely isolated from User A's wishlist (Zero IDOR)
        using (ActAsUser(userB, "Customer"))
        {
            var userBList = await _favoriteHotelAppService.GetFavoriteHotelIdsAsync();
            userBList.ShouldBeEmpty();

            // User B adds hotel1, then User A calls ClearAllAsync -> must NOT delete User B's favorite
            await _favoriteHotelAppService.AddAsync(hotel1.Id);
        }

        using (ActAsUser(userA, "Customer"))
        {
            await _favoriteHotelAppService.ClearAllAsync();
            var userAAfterClear = await _favoriteHotelAppService.GetFavoriteHotelIdsAsync();
            userAAfterClear.ShouldBeEmpty();
        }

        using (ActAsUser(userB, "Customer"))
        {
            var userBAfterUserAClear = await _favoriteHotelAppService.GetFavoriteHotelIdsAsync();
            userBAfterUserAClear.Count.ShouldBe(1);
            userBAfterUserAClear.ShouldContain(hotel1.Id);
        }
    }
}
