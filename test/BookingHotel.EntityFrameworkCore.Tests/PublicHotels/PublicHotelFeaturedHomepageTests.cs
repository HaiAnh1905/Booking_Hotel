using System;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Hotels;
using BookingHotel.PublicHotels;
using BookingHotel.Reviews;
using BookingHotel.Rooms;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Xunit;

namespace BookingHotel.EntityFrameworkCore.PublicHotels;

[Collection(BookingHotelTestConsts.CollectionDefinitionName)]
public class PublicHotelFeaturedHomepageTests : BookingHotelEntityFrameworkCoreTestBase
{
    private readonly IPublicHotelAppService _publicHotelAppService;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<HotelImage, Guid> _hotelImageRepository;
    private readonly IRepository<RoomType, Guid> _roomTypeRepository;
    private readonly IRepository<Room, Guid> _roomRepository;
    private readonly IRepository<RatePlan, Guid> _ratePlanRepository;
    private readonly IRepository<HotelRatePlan, Guid> _hotelRatePlanRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<Review, Guid> _reviewRepository;
    private readonly IdentityUserManager _userManager;

    public PublicHotelFeaturedHomepageTests()
    {
        _publicHotelAppService = GetRequiredService<IPublicHotelAppService>();
        _hotelRepository = GetRequiredService<IRepository<Hotel, Guid>>();
        _hotelImageRepository = GetRequiredService<IRepository<HotelImage, Guid>>();
        _roomTypeRepository = GetRequiredService<IRepository<RoomType, Guid>>();
        _roomRepository = GetRequiredService<IRepository<Room, Guid>>();
        _ratePlanRepository = GetRequiredService<IRepository<RatePlan, Guid>>();
        _hotelRatePlanRepository = GetRequiredService<IRepository<HotelRatePlan, Guid>>();
        _bookingRepository = GetRequiredService<IRepository<Booking, Guid>>();
        _reviewRepository = GetRequiredService<IRepository<Review, Guid>>();
        _userManager = GetRequiredService<IdentityUserManager>();
    }

    [Fact]
    public async Task GetFeaturedAsync_Should_Aggregate_PopularDestinations_FilterByCity_And_RankByBookableAndReviews()
    {
        var tag = $"RM44_{Guid.NewGuid():N}"[..12];
        var cityA = $"CityA_{tag}";
        var cityB = $"CityB_{tag}";
        var cityUnpriced = $"CityC_{tag}";

        // City A - Hotel 1: 4-star, bookable, price 900k, high review 4.9 -> should rank above unreviewed 5-star!
        var hA1 = await CreateOperatingHotelAsync($"{tag} Reviewed Gem", $"{tag}A1", cityA, 4, "/img/a1.jpg", 900_000m, tag);
        // City A - Hotel 2: 5-star, bookable, price 1,500k, 0 reviews
        var hA2 = await CreateOperatingHotelAsync($"{tag} Unreviewed Luxury", $"{tag}A2", cityA, 5, "/img/a2.jpg", 1_500_000m, tag);
        // City B - Hotel 1: 3-star, bookable, price 500k
        var hB1 = await CreateOperatingHotelAsync($"{tag} Coastal Stay", $"{tag}B1", cityB, 3, "/img/b1.jpg", 500_000m, tag);
        // City C - Operating hotel whose only active rate plan requires MinNights = 5 (yields StartingNightlyPrice == null on 1-night homepage window; verifies F2)
        var hC1 = new Hotel(
            Guid.NewGuid(),
            $"{tag} Unpriced Hotel",
            $"{tag}C1",
            "99 Test Rd",
            cityUnpriced,
            "0909998888",
            "c1@example.com",
            3,
            10,
            "Admin");
        await _hotelRepository.InsertAsync(hC1, autoSave: true);
        var rtUnpriced = new RoomType(Guid.NewGuid(), hC1.Id, "Unpriced Standard", 600_000m, 2, 2, 24);
        await _roomTypeRepository.InsertAsync(rtUnpriced, autoSave: true);
        await _roomRepository.InsertAsync(new Room(Guid.NewGuid(), hC1.Id, rtUnpriced.Id, "101", 1), autoSave: true);
        var rpUnpriced = new RatePlan(Guid.NewGuid(), "Long Stay Plan", $"RP_C1_{tag}", "Min 5 nights", true, false, 24, 0m);
        await _ratePlanRepository.InsertAsync(rpUnpriced, autoSave: true);
        await _hotelRatePlanRepository.InsertAsync(
            new HotelRatePlan(Guid.NewGuid(), hC1.Id, rtUnpriced.Id, rpUnpriced.Id, isActive: true, customBasePrice: 600_000m, minNights: 5),
            autoSave: true);

        // Create a real verified guest review (5/5 -> 5.0) for hA1
        var reviewer = new IdentityUser(Guid.NewGuid(), $"{tag.ToLowerInvariant()}@example.com", $"{tag.ToLowerInvariant()}@example.com");
        (await _userManager.CreateAsync(reviewer, "Test@12345!")).Succeeded.ShouldBeTrue();

        var completedBooking = new Booking(
            Guid.NewGuid(),
            hA1.Id,
            $"BK-{tag}",
            "Guest Reviewer",
            "0901234567",
            reviewer.Email,
            DateTime.UtcNow.Date.AddDays(-3),
            DateTime.UtcNow.Date.AddDays(-1),
            1_800_000m)
        {
            GuestId = reviewer.Id,
            BookingStatus = BookingStatus.Completed
        };
        await _bookingRepository.InsertAsync(completedBooking, autoSave: true);

        var review = new Review(
            Guid.NewGuid(),
            hA1.Id,
            reviewer.Id,
            completedBooking.Id,
            5,
            5,
            5,
            5,
            "Wonderful stay!");
        await _reviewRepository.InsertAsync(review, autoSave: true);

        // 1. All-cities featured query
        var allResult = await _publicHotelAppService.GetFeaturedAsync(maxCount: 12);

        allResult.PopularDestinations.ShouldNotBeNull();
        var destA = allResult.PopularDestinations.FirstOrDefault(d => d.City == cityA);
        destA.ShouldNotBeNull();
        destA.HotelCount.ShouldBe(2);
        destA.StartingNightlyPrice.ShouldBe(900_000m);
        destA.ThumbnailUrl.ShouldBe("/img/a1.jpg");

        var destC = allResult.PopularDestinations.FirstOrDefault(d => d.City == cityUnpriced);
        destC.ShouldNotBeNull();
        destC.HotelCount.ShouldBe(1);
        destC.StartingNightlyPrice.ShouldBeNull();

        // Q3: A ranking: reviewed bookable hA1 (4-star, 5.0 review) must rank ahead of unreviewed hA2 (5-star, 0 reviews)
        var idxA1 = allResult.Hotels.FindIndex(h => h.Id == hA1.Id);
        var idxA2 = allResult.Hotels.FindIndex(h => h.Id == hA2.Id);
        idxA1.ShouldBeGreaterThanOrEqualTo(0);
        idxA2.ShouldBeGreaterThan(idxA1);

        // 2. City-filtered query (case-insensitive) keeps platform-wide PopularDestinations intact
        var cityBResult = await _publicHotelAppService.GetFeaturedAsync(maxCount: 6, city: cityB.ToLowerInvariant());
        cityBResult.Hotels.Count.ShouldBe(1);
        cityBResult.Hotels[0].Id.ShouldBe(hB1.Id);
        cityBResult.PopularDestinations.Any(d => d.City == cityA).ShouldBeTrue();
        cityBResult.PopularDestinations.Any(d => d.City == cityB).ShouldBeTrue();
    }

    private async Task<Hotel> CreateOperatingHotelAsync(
        string name,
        string code,
        string city,
        int starRating,
        string thumbUrl,
        decimal nightlyPrice,
        string tag)
    {
        var hotel = new Hotel(
            Guid.NewGuid(),
            name,
            code,
            "123 Beach St",
            city,
            "0901112222",
            $"{code.ToLowerInvariant()}@example.com",
            starRating,
            20,
            "Admin");
        await _hotelRepository.InsertAsync(hotel, autoSave: true);
        await _hotelImageRepository.InsertAsync(
            new HotelImage(Guid.NewGuid(), hotel.Id, thumbUrl, $"pub-{code}", "Main", true, 1),
            autoSave: true);

        var rt = new RoomType(Guid.NewGuid(), hotel.Id, "Standard", nightlyPrice, 2, 2, 28);
        await _roomTypeRepository.InsertAsync(rt, autoSave: true);
        await _roomRepository.InsertAsync(new Room(Guid.NewGuid(), hotel.Id, rt.Id, "101", 1), autoSave: true);

        var rp = new RatePlan(Guid.NewGuid(), "Standard Plan", $"RP_{code}_{tag}", "Standard", true, false, 24, 0m);
        await _ratePlanRepository.InsertAsync(rp, autoSave: true);
        await _hotelRatePlanRepository.InsertAsync(
            new HotelRatePlan(Guid.NewGuid(), hotel.Id, rt.Id, rp.Id, isActive: true, customBasePrice: nightlyPrice),
            autoSave: true);

        return hotel;
    }
}
