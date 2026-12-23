using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.Manager.Promotions;
using BookingHotel.Promotions;
using BookingHotel.Rooms;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Security.Claims;
using Volo.Abp.Timing;
using Xunit;

namespace BookingHotel.EntityFrameworkCore.Manager;

[Collection(BookingHotelTestConsts.CollectionDefinitionName)]
public class ManagerPromotionAppServiceTests : BookingHotelEntityFrameworkCoreTestBase
{
    private readonly IManagerPromotionAppService _promotionAppService;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<RoomType, Guid> _roomTypeRepository;
    private readonly IRepository<Promotion, Guid> _promotionRepository;
    private readonly IRepository<UserHotelAssignment, Guid> _assignmentRepository;
    private readonly ICurrentPrincipalAccessor _principalAccessor;
    private readonly IClock _clock;

    public ManagerPromotionAppServiceTests()
    {
        _promotionAppService = GetRequiredService<IManagerPromotionAppService>();
        _hotelRepository = GetRequiredService<IRepository<Hotel, Guid>>();
        _roomTypeRepository = GetRequiredService<IRepository<RoomType, Guid>>();
        _promotionRepository = GetRequiredService<IRepository<Promotion, Guid>>();
        _assignmentRepository = GetRequiredService<IRepository<UserHotelAssignment, Guid>>();
        _principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
        _clock = GetRequiredService<IClock>();
    }

    private IDisposable ActAsManager(Guid userId, params string[] roles)
    {
        var claims = new List<Claim>
        {
            new Claim(AbpClaimTypes.UserId, userId.ToString()),
            new Claim(AbpClaimTypes.UserName, $"mgr_{userId:N}"),
            new Claim(AbpClaimTypes.Email, $"mgr_{userId:N}@hotel.vn")
        };
        foreach (var role in roles)
        {
            claims.Add(new Claim(AbpClaimTypes.Role, role));
        }

        return _principalAccessor.Change(new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth")));
    }

    private async Task<(Hotel Hotel, RoomType RoomType)> SeedHotelWithRoomTypeAsync(string suffix)
    {
        var hotel = new Hotel(
            Guid.NewGuid(),
            $"Promo Hotel {suffix}",
            $"PH-{suffix}",
            "123 Nguyen Hue",
            "Da Nang",
            "02363888999",
            $"promo{suffix.ToLowerInvariant()}@hotel.vn",
            4,
            25,
            "Manager");
        await _hotelRepository.InsertAsync(hotel, autoSave: true);

        var roomType = new RoomType(Guid.NewGuid(), hotel.Id, $"Deluxe {suffix}", 1_200_000m);
        await _roomTypeRepository.InsertAsync(roomType, autoSave: true);

        return (hotel, roomType);
    }

    private async Task AssignManagerAsync(Guid userId, Guid hotelId)
    {
        var assignment = new UserHotelAssignment(
            Guid.NewGuid(),
            userId,
            hotelId,
            isPrimary: true,
            tenantId: null);
        await _assignmentRepository.InsertAsync(assignment, autoSave: true);
    }

    [Fact]
    public async Task Should_Create_List_Update_Toggle_SoftDelete_And_Reuse_Code()
    {
        var managerId = Guid.NewGuid();
        var (hotel, roomType) = await SeedHotelWithRoomTypeAsync("CRUD1");
        await AssignManagerAsync(managerId, hotel.Id);

        var today = _clock.Now.Date;

        using (ActAsManager(managerId, BookingHotelRoleConsts.HotelManager))
        {
            // 1. Create active percentage promotion scoped to specific room type
            var created = await _promotionAppService.CreateAsync(new CreateUpdatePromotionDto
            {
                HotelId = hotel.Id,
                Code = " summer26 ",
                Name = "Summer Sale 2026",
                Description = "15% off deluxe rooms",
                DiscountType = PromotionDiscountType.Percentage,
                DiscountValue = 15m,
                MaxDiscountAmount = 500_000m,
                StartDate = today.AddDays(-1),
                EndDate = today.AddDays(10),
                MinOrderAmount = 1_000_000m,
                MinNights = 2,
                MaxUsageCount = 50,
                MaxUsagePerCustomer = 2,
                ScopeType = PromotionScopeType.SpecificRoomTypes,
                TargetIds = new List<Guid> { roomType.Id },
                IsActive = true
            });

            created.Code.ShouldBe("SUMMER26");
            created.ComputedStatus.ShouldBe(PromotionStatus.Active);
            created.CanDelete.ShouldBeTrue();
            created.IsCodeAndTypeLocked.ShouldBeFalse();
            created.TargetNames.ShouldContain(roomType.Name);

            // 2. Duplicate code in same hotel -> rejected
            var dupEx = await Should.ThrowAsync<BusinessException>(async () =>
            {
                await _promotionAppService.CreateAsync(new CreateUpdatePromotionDto
                {
                    HotelId = hotel.Id,
                    Code = "SUMMER26",
                    Name = "Duplicate",
                    DiscountType = PromotionDiscountType.FixedAmount,
                    DiscountValue = 100_000m,
                    StartDate = today,
                    EndDate = today.AddDays(5),
                    ScopeType = PromotionScopeType.AllRooms,
                    IsActive = true
                });
            });
            dupEx.Code.ShouldBe("BookingHotel:PromotionCodeAlreadyExists");

            // 3. GetList KPIs & Filtering
            var listRes = await _promotionAppService.GetListAsync(new GetManagerPromotionsInput
            {
                HotelId = hotel.Id,
                Filter = "SUMMER",
                Status = PromotionStatus.Active
            });
            listRes.Summary.TotalCount.ShouldBe(1);
            listRes.Summary.ActiveCount.ShouldBe(1);
            listRes.TotalCount.ShouldBe(1);

            // 4. Update to FixedAmount -> clears MaxDiscountAmount & switches to Scheduled
            var updated = await _promotionAppService.UpdateAsync(created.Id, new CreateUpdatePromotionDto
            {
                HotelId = hotel.Id,
                Code = "SUMMER26",
                Name = "Summer Fixed 2026",
                DiscountType = PromotionDiscountType.FixedAmount,
                DiscountValue = 250_000m,
                MaxDiscountAmount = 999_999m,
                StartDate = today.AddDays(5),
                EndDate = today.AddDays(20),
                ScopeType = PromotionScopeType.AllRooms,
                IsActive = true
            });
            updated.DiscountType.ShouldBe(PromotionDiscountType.FixedAmount);
            updated.MaxDiscountAmount.ShouldBeNull();
            updated.ComputedStatus.ShouldBe(PromotionStatus.Scheduled);

            // 5. ToggleActive -> Paused
            var paused = await _promotionAppService.ToggleActiveAsync(created.Id);
            paused.IsActive.ShouldBeFalse();
            paused.ComputedStatus.ShouldBe(PromotionStatus.Paused);

            // 6. Soft delete (UsedCount == 0) & reuse same code "SUMMER26"
            await _promotionAppService.DeleteAsync(created.Id);
            var afterDelete = await _promotionAppService.GetListAsync(new GetManagerPromotionsInput
            {
                HotelId = hotel.Id
            });
            afterDelete.TotalCount.ShouldBe(0);

            var recreated = await _promotionAppService.CreateAsync(new CreateUpdatePromotionDto
            {
                HotelId = hotel.Id,
                Code = "SUMMER26",
                Name = "Reused Summer Code",
                DiscountType = PromotionDiscountType.Percentage,
                DiscountValue = 20m,
                StartDate = today,
                EndDate = today.AddDays(7),
                ScopeType = PromotionScopeType.AllRooms,
                IsActive = true
            });
            recreated.Code.ShouldBe("SUMMER26");
        }
    }

    [Fact]
    public async Task Should_Enforce_Q3_Locks_When_UsedCount_Greater_Than_Zero_And_Validate_Rules()
    {
        var managerId = Guid.NewGuid();
        var (hotel, _) = await SeedHotelWithRoomTypeAsync("Q3LOCK");
        await AssignManagerAsync(managerId, hotel.Id);
        var today = _clock.Now.Date;

        using (ActAsManager(managerId, BookingHotelRoleConsts.HotelManager))
        {
            var created = await _promotionAppService.CreateAsync(new CreateUpdatePromotionDto
            {
                HotelId = hotel.Id,
                Code = "VIP10",
                Name = "VIP 10%",
                DiscountType = PromotionDiscountType.Percentage,
                DiscountValue = 10m,
                StartDate = today,
                EndDate = today.AddDays(10),
                MaxUsageCount = 10,
                ScopeType = PromotionScopeType.AllRooms,
                IsActive = true
            });

            // Simulate 3 recorded usages
            await WithUnitOfWorkAsync(async () =>
            {
                var entity = await _promotionRepository.GetAsync(created.Id);
                entity.IncrementUsedCount(3);
                await _promotionRepository.UpdateAsync(entity, autoSave: true);
            });

            var fetched = await _promotionAppService.GetAsync(created.Id);
            fetched.UsedCount.ShouldBe(3);
            fetched.CanDelete.ShouldBeFalse();
            fetched.IsCodeAndTypeLocked.ShouldBeTrue();

            // Q3: Changing Code when UsedCount > 0 -> blocked
            var changeCodeEx = await Should.ThrowAsync<BusinessException>(async () =>
            {
                await _promotionAppService.UpdateAsync(created.Id, new CreateUpdatePromotionDto
                {
                    HotelId = hotel.Id,
                    Code = "VIP10NEW",
                    Name = "VIP 10%",
                    DiscountType = PromotionDiscountType.Percentage,
                    DiscountValue = 12m,
                    StartDate = today,
                    EndDate = today.AddDays(10),
                    MaxUsageCount = 10,
                    ScopeType = PromotionScopeType.AllRooms,
                    IsActive = true
                });
            });
            changeCodeEx.Code.ShouldBe("BookingHotel:PromotionImmutableFieldWhenUsed");

            // Q3: Changing DiscountType when UsedCount > 0 -> blocked
            var changeTypeEx = await Should.ThrowAsync<BusinessException>(async () =>
            {
                await _promotionAppService.UpdateAsync(created.Id, new CreateUpdatePromotionDto
                {
                    HotelId = hotel.Id,
                    Code = "VIP10",
                    Name = "VIP Fixed",
                    DiscountType = PromotionDiscountType.FixedAmount,
                    DiscountValue = 100_000m,
                    StartDate = today,
                    EndDate = today.AddDays(10),
                    MaxUsageCount = 10,
                    ScopeType = PromotionScopeType.AllRooms,
                    IsActive = true
                });
            });
            changeTypeEx.Code.ShouldBe("BookingHotel:PromotionImmutableFieldWhenUsed");

            // Q3: Lowering MaxUsageCount below UsedCount (3) -> blocked
            var maxUsageEx = await Should.ThrowAsync<BusinessException>(async () =>
            {
                await _promotionAppService.UpdateAsync(created.Id, new CreateUpdatePromotionDto
                {
                    HotelId = hotel.Id,
                    Code = "VIP10",
                    Name = "VIP 10%",
                    DiscountType = PromotionDiscountType.Percentage,
                    DiscountValue = 10m,
                    StartDate = today,
                    EndDate = today.AddDays(10),
                    MaxUsageCount = 2,
                    ScopeType = PromotionScopeType.AllRooms,
                    IsActive = true
                });
            });
            maxUsageEx.Code.ShouldBe("BookingHotel:PromotionMaxUsageBelowUsedCount");

            // Q3: Deleting when UsedCount > 0 -> blocked
            var deleteEx = await Should.ThrowAsync<BusinessException>(async () =>
            {
                await _promotionAppService.DeleteAsync(created.Id);
            });
            deleteEx.Code.ShouldBe("BookingHotel:PromotionInUseCannotDelete");

            // Allowed update (keep Code & DiscountType, increase value & extend dates)
            var updated = await _promotionAppService.UpdateAsync(created.Id, new CreateUpdatePromotionDto
            {
                HotelId = hotel.Id,
                Code = "VIP10",
                Name = "VIP 15% Extended",
                DiscountType = PromotionDiscountType.Percentage,
                DiscountValue = 15m,
                StartDate = today,
                EndDate = today.AddDays(30),
                MaxUsageCount = 20,
                ScopeType = PromotionScopeType.AllRooms,
                IsActive = true
            });
            updated.DiscountValue.ShouldBe(15m);
            updated.MaxUsageCount.ShouldBe(20);
        }
    }

    [Fact]
    public async Task Should_Block_Cross_Hotel_Idor_And_Invalid_Scope_Targets()
    {
        var managerA = Guid.NewGuid();
        var managerB = Guid.NewGuid();
        var (hotelA, roomTypeA) = await SeedHotelWithRoomTypeAsync("IDORA");
        var (hotelB, roomTypeB) = await SeedHotelWithRoomTypeAsync("IDORB");
        await AssignManagerAsync(managerA, hotelA.Id);
        await AssignManagerAsync(managerB, hotelB.Id);
        var today = _clock.Now.Date;

        Guid promoAId;
        using (ActAsManager(managerA, BookingHotelRoleConsts.HotelManager))
        {
            // Passing Hotel B's RoomTypeId into Hotel A promotion -> rejected (F3)
            var invalidScopeEx = await Should.ThrowAsync<BusinessException>(async () =>
            {
                await _promotionAppService.CreateAsync(new CreateUpdatePromotionDto
                {
                    HotelId = hotelA.Id,
                    Code = "CROSSRT",
                    Name = "Cross RoomType",
                    DiscountType = PromotionDiscountType.Percentage,
                    DiscountValue = 10m,
                    StartDate = today,
                    EndDate = today.AddDays(5),
                    ScopeType = PromotionScopeType.SpecificRoomTypes,
                    TargetIds = new List<Guid> { roomTypeB.Id },
                    IsActive = true
                });
            });
            invalidScopeEx.Code.ShouldBe("BookingHotel:PromotionInvalidScopeTargets");

            var created = await _promotionAppService.CreateAsync(new CreateUpdatePromotionDto
            {
                HotelId = hotelA.Id,
                Code = "HOTELA10",
                Name = "Hotel A Promo",
                DiscountType = PromotionDiscountType.Percentage,
                DiscountValue = 10m,
                StartDate = today,
                EndDate = today.AddDays(5),
                ScopeType = PromotionScopeType.SpecificRoomTypes,
                TargetIds = new List<Guid> { roomTypeA.Id },
                IsActive = true
            });
            promoAId = created.Id;
        }

        // Manager B tries to access/toggle/delete Hotel A's promotion -> CrossHotelOperationForbidden
        using (ActAsManager(managerB, BookingHotelRoleConsts.HotelManager))
        {
            var getEx = await Should.ThrowAsync<BusinessException>(() => _promotionAppService.GetAsync(promoAId));
            getEx.Code.ShouldBe("BookingHotel:CrossHotelOperationForbidden");

            var toggleEx = await Should.ThrowAsync<BusinessException>(() => _promotionAppService.ToggleActiveAsync(promoAId));
            toggleEx.Code.ShouldBe("BookingHotel:CrossHotelOperationForbidden");

            var delEx = await Should.ThrowAsync<BusinessException>(() => _promotionAppService.DeleteAsync(promoAId));
            delEx.Code.ShouldBe("BookingHotel:CrossHotelOperationForbidden");
        }
    }
}
