using System;
using System.Threading.Tasks;
using BookingHotel.Hotels.Dtos;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Modularity;
using Volo.Abp.Timing;
using Xunit;

namespace BookingHotel.Hotels;

public abstract class HotelAppServiceTests<TStartupModule> : BookingHotelApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    protected IHotelAppService HotelAppService { get; }
    protected IClock Clock { get; }

    protected HotelAppServiceTests()
    {
        HotelAppService = GetRequiredService<IHotelAppService>();
        Clock = GetRequiredService<IClock>();
    }

    [Fact]
    public async Task Should_Create_Update_RejectDuplicateCode_And_Suspend_Activate_Hotel()
    {
        var code = "HT-" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var created = await HotelAppService.CreateAsync(new CreateUpdateHotelDto
        {
            Name = "Booking Hotel Landmark " + code,
            Code = code,
            Address = "720 Dien Bien Phu",
            City = "Ho Chi Minh",
            Phone = "02838889999",
            Email = $"landmark.{code.ToLowerInvariant()}@bookinghotel.vn",
            StarRating = 5,
            RoomCount = 100,
            ManagerName = "Nguyen Quan Ly"
        });

        created.Id.ShouldNotBe(Guid.Empty);
        created.Code.ShouldBe(code);
        created.Status.ShouldBe(HotelStatus.Operating);

        // Duplicate code must be rejected
        await Should.ThrowAsync<BusinessException>(async () =>
        {
            await HotelAppService.CreateAsync(new CreateUpdateHotelDto
            {
                Name = "Another Hotel Same Code",
                Code = code,
                Address = "123 Street",
                City = "Ha Noi",
                Phone = "02438889999",
                Email = "dup@bookinghotel.vn",
                StarRating = 4,
                RoomCount = 40
            });
        });

        // Update hotel
        var updated = await HotelAppService.UpdateAsync(created.Id, new CreateUpdateHotelDto
        {
            Name = "Booking Hotel Landmark Updated " + code,
            Code = code,
            Address = "720A Dien Bien Phu",
            City = "Ho Chi Minh",
            Phone = "02838889999",
            Email = $"landmark.{code.ToLowerInvariant()}@bookinghotel.vn",
            StarRating = 5,
            RoomCount = 120,
            ManagerName = "Nguyen Quan Ly"
        });
        updated.RoomCount.ShouldBe(120);

        // Suspend and re-activate
        var suspendResult = await HotelAppService.SuspendAsync(created.Id, new SuspendHotelInputDto
        {
            SuspensionType = SuspensionType.Scheduled,
            StartDate = Clock.Now.Date.AddDays(35),
            EndDate = Clock.Now.Date.AddDays(45),
            Reason = "Scheduled lobby renovation"
        });
        suspendResult.ShouldNotBeNull();

        var afterSuspend = await HotelAppService.GetAsync(created.Id);
        afterSuspend.Status.ShouldNotBe(HotelStatus.Operating);

        var activated = await HotelAppService.ActivateAsync(created.Id);
        activated.Status.ShouldBe(HotelStatus.Operating);
    }
}
