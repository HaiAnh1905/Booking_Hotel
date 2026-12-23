using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.Permissions;
using BookingHotel.Promotions;
using BookingHotel.SystemPromotions;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.MultiTenancy;
using Volo.Abp.PermissionManagement;
using Volo.Abp.Security.Claims;
using Volo.Abp.Timing;
using Xunit;

namespace BookingHotel.EntityFrameworkCore.SystemPromotions;

[Collection(BookingHotelTestConsts.CollectionDefinitionName)]
public class SystemPromotionAppServiceTests : BookingHotelEntityFrameworkCoreTestBase
{
    private readonly ISystemPromotionAppService _systemPromotionAppService;
    private readonly IRepository<PlatformPromotion, Guid> _platformPromotionRepository;
    private readonly IRepository<Promotion, Guid> _hotelPromotionRepository;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IPermissionManager _permissionManager;
    private readonly ICurrentTenant _currentTenant;
    private readonly ICurrentPrincipalAccessor _principalAccessor;
    private readonly IClock _clock;

    public SystemPromotionAppServiceTests()
    {
        _systemPromotionAppService = GetRequiredService<ISystemPromotionAppService>();
        _platformPromotionRepository = GetRequiredService<IRepository<PlatformPromotion, Guid>>();
        _hotelPromotionRepository = GetRequiredService<IRepository<Promotion, Guid>>();
        _hotelRepository = GetRequiredService<IRepository<Hotel, Guid>>();
        _permissionManager = GetRequiredService<IPermissionManager>();
        _currentTenant = GetRequiredService<ICurrentTenant>();
        _principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
        _clock = GetRequiredService<IClock>();
    }

    private IDisposable ActAsHostAdmin(Guid userId)
    {
        var claims = new List<Claim>
        {
            new Claim(AbpClaimTypes.UserId, userId.ToString()),
            new Claim(AbpClaimTypes.UserName, $"sysadmin_{userId:N}"),
            new Claim(AbpClaimTypes.Email, $"sysadmin_{userId:N}@bookinghotel.vn"),
            new Claim(AbpClaimTypes.Role, BookingHotelRoleConsts.SystemAdmin)
        };

        return _principalAccessor.Change(new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth")));
    }

    [Fact]
    public async Task Should_Create_List_Filter_OrderDesc_Update_Toggle_SoftDelete_And_Reuse_Code()
    {
        var adminId = Guid.NewGuid();
        var today = _clock.Now.Date;

        using (ActAsHostAdmin(adminId))
        {
            // 1. Create active percentage platform promotion (tests trimming & uppercase normalization)
            var activePromo = await _systemPromotionAppService.CreateAsync(new CreateUpdateSystemPromotionDto
            {
                Code = " bh-summer27 ",
                Name = "Booking Hotel Summer 2027",
                Description = "Platform-wide 20% off",
                DiscountType = PromotionDiscountType.Percentage,
                DiscountValue = 20m,
                MaxDiscountAmount = 500_000m,
                StartDate = today.AddDays(-1),
                EndDate = today.AddDays(15),
                MinOrderAmount = 1_000_000m,
                MinNights = 2,
                MaxUsageCount = 100,
                MaxUsagePerCustomer = 2,
                IsActive = true
            });

            activePromo.Code.ShouldBe("BH-SUMMER27");
            activePromo.ComputedStatus.ShouldBe(PromotionStatus.Active);
            activePromo.CanDelete.ShouldBeTrue();
            activePromo.IsCodeAndTypeLocked.ShouldBeFalse();

            // 2. Create scheduled fixed-amount platform promotion (verify MaxDiscountAmount cleared to null)
            await Task.Delay(20);
            var scheduledPromo = await _systemPromotionAppService.CreateAsync(new CreateUpdateSystemPromotionDto
            {
                Code = "BH-NEWYEAR",
                Name = "New Year Mega Deal",
                DiscountType = PromotionDiscountType.FixedAmount,
                DiscountValue = 150_000m,
                MaxDiscountAmount = 999_999m,
                StartDate = today.AddDays(10),
                EndDate = today.AddDays(30),
                IsActive = true
            });

            scheduledPromo.MaxDiscountAmount.ShouldBeNull();
            scheduledPromo.ComputedStatus.ShouldBe(PromotionStatus.Scheduled);

            // 3. List all: verify 4 real KPIs & CreationTime DESC order (F4)
            var listAll = await _systemPromotionAppService.GetListAsync(new GetSystemPromotionsInput());
            listAll.Summary.TotalCount.ShouldBeGreaterThanOrEqualTo(2);
            listAll.Summary.ActiveCount.ShouldBeGreaterThanOrEqualTo(1);
            listAll.Summary.ScheduledCount.ShouldBeGreaterThanOrEqualTo(1);
            listAll.Items.First().Id.ShouldBe(scheduledPromo.Id);

            // 4. Filter by keyword + status + discountType
            var filtered = await _systemPromotionAppService.GetListAsync(new GetSystemPromotionsInput
            {
                Filter = "summer27",
                Status = PromotionStatus.Active,
                DiscountType = PromotionDiscountType.Percentage
            });
            filtered.TotalCount.ShouldBe(1);
            filtered.Items.Single().Id.ShouldBe(activePromo.Id);

            // 5. Duplicate code check throws PlatformPromotionCodeAlreadyExists (F2)
            var dupEx = await Should.ThrowAsync<BusinessException>(() =>
                _systemPromotionAppService.CreateAsync(new CreateUpdateSystemPromotionDto
                {
                    Code = "bh-summer27",
                    Name = "Duplicate",
                    DiscountType = PromotionDiscountType.Percentage,
                    DiscountValue = 10m,
                    StartDate = today,
                    EndDate = today.AddDays(5),
                    IsActive = true
                }));
            dupEx.Code.ShouldBe("BookingHotel:PlatformPromotionCodeAlreadyExists");

            // 6. Update unused promotion (can change Code & DiscountType)
            var updated = await _systemPromotionAppService.UpdateAsync(activePromo.Id, new CreateUpdateSystemPromotionDto
            {
                Code = "BH-SUMMER27-V2",
                Name = "Booking Hotel Summer 2027 Updated",
                Description = "Updated fixed discount",
                DiscountType = PromotionDiscountType.FixedAmount,
                DiscountValue = 250_000m,
                MaxDiscountAmount = 100_000m,
                StartDate = today.AddDays(-1),
                EndDate = today.AddDays(20),
                MinOrderAmount = 500_000m,
                MinNights = 1,
                MaxUsageCount = 200,
                MaxUsagePerCustomer = 3,
                IsActive = true
            });
            updated.Code.ShouldBe("BH-SUMMER27-V2");
            updated.DiscountType.ShouldBe(PromotionDiscountType.FixedAmount);
            updated.MaxDiscountAmount.ShouldBeNull();

            // 7. Toggle active -> Paused, then back -> Active
            var paused = await _systemPromotionAppService.ToggleActiveAsync(updated.Id);
            paused.IsActive.ShouldBeFalse();
            paused.ComputedStatus.ShouldBe(PromotionStatus.Paused);

            var reactivated = await _systemPromotionAppService.ToggleActiveAsync(updated.Id);
            reactivated.IsActive.ShouldBeTrue();
            reactivated.ComputedStatus.ShouldBe(PromotionStatus.Active);

            // 8. Soft delete unused promotion & reuse its code
            await _systemPromotionAppService.DeleteAsync(updated.Id);
            var reused = await _systemPromotionAppService.CreateAsync(new CreateUpdateSystemPromotionDto
            {
                Code = "BH-SUMMER27-V2",
                Name = "Reused Code Campaign",
                DiscountType = PromotionDiscountType.Percentage,
                DiscountValue = 15m,
                StartDate = today,
                EndDate = today.AddDays(10),
                IsActive = true
            });
            reused.Code.ShouldBe("BH-SUMMER27-V2");
        }
    }

    [Fact]
    public async Task Should_Keep_Code_Namespace_Independent_From_Hotel_Promotions_Q3B()
    {
        var adminId = Guid.NewGuid();
        var today = _clock.Now.Date;

        // Seed a hotel-level Promotion with code "SHAREDCODE"
        var hotel = new Hotel(
            Guid.NewGuid(),
            "Independent Promo Hotel",
            "IPH-01",
            "10 Tran Phu",
            "Da Nang",
            "02363999111",
            "iph@hotel.vn",
            4,
            20,
            "Manager");
        await _hotelRepository.InsertAsync(hotel, autoSave: true);

        var hotelPromo = new Promotion(
            id: Guid.NewGuid(),
            tenantId: null,
            hotelId: hotel.Id,
            code: "SHAREDCODE",
            name: "Hotel Own Deal",
            description: null,
            discountType: PromotionDiscountType.Percentage,
            discountValue: 10m,
            maxDiscountAmount: 200_000m,
            startDate: today,
            endDate: today.AddDays(10),
            minOrderAmount: null,
            minNights: null,
            maxUsageCount: null,
            maxUsagePerCustomer: null,
            scopeType: PromotionScopeType.AllRooms,
            targetIdsJson: null,
            isActive: true);
        await _hotelPromotionRepository.InsertAsync(hotelPromo, autoSave: true);

        // Creating a PlatformPromotion with the exact same code MUST succeed (Q3: B stacking isolation)
        using (ActAsHostAdmin(adminId))
        {
            var platformPromo = await _systemPromotionAppService.CreateAsync(new CreateUpdateSystemPromotionDto
            {
                Code = "SHAREDCODE",
                Name = "Platform Stackable Deal",
                DiscountType = PromotionDiscountType.FixedAmount,
                DiscountValue = 100_000m,
                StartDate = today,
                EndDate = today.AddDays(10),
                IsActive = true
            });

            platformPromo.Code.ShouldBe("SHAREDCODE");
        }
    }

    [Fact]
    public async Task Should_Enforce_UsedCount_Locks_And_Validation_Boundaries()
    {
        var adminId = Guid.NewGuid();
        var today = _clock.Now.Date;

        using (ActAsHostAdmin(adminId))
        {
            // Validation boundaries: % > 100
            var pctEx = await Should.ThrowAsync<BusinessException>(() =>
                _systemPromotionAppService.CreateAsync(new CreateUpdateSystemPromotionDto
                {
                    Code = "BADPCT",
                    Name = "Invalid Percent",
                    DiscountType = PromotionDiscountType.Percentage,
                    DiscountValue = 120m,
                    StartDate = today,
                    EndDate = today.AddDays(5),
                    IsActive = true
                }));
            pctEx.Code.ShouldBe("BookingHotel:PromotionDiscountValueInvalid");

            // Validation boundaries: EndDate < StartDate
            var dateEx = await Should.ThrowAsync<BusinessException>(() =>
                _systemPromotionAppService.CreateAsync(new CreateUpdateSystemPromotionDto
                {
                    Code = "BADDATE",
                    Name = "Invalid Date",
                    DiscountType = PromotionDiscountType.Percentage,
                    DiscountValue = 10m,
                    StartDate = today.AddDays(5),
                    EndDate = today,
                    IsActive = true
                }));
            dateEx.Code.ShouldBe("BookingHotel:PromotionInvalidDateRange");

            // Validation boundaries: MaxUsagePerCustomer > MaxUsageCount
            var perCustEx = await Should.ThrowAsync<BusinessException>(() =>
                _systemPromotionAppService.CreateAsync(new CreateUpdateSystemPromotionDto
                {
                    Code = "BADLIMIT",
                    Name = "Invalid Limit",
                    DiscountType = PromotionDiscountType.Percentage,
                    DiscountValue = 10m,
                    StartDate = today,
                    EndDate = today.AddDays(5),
                    MaxUsageCount = 5,
                    MaxUsagePerCustomer = 10,
                    IsActive = true
                }));
            perCustEx.Code.ShouldBe("BookingHotel:PromotionPerCustomerExceedsTotalUsage");

            // Create valid promotion and simulate 3 usages
            var created = await _systemPromotionAppService.CreateAsync(new CreateUpdateSystemPromotionDto
            {
                Code = "LOCKED-BH",
                Name = "Used Platform Deal",
                DiscountType = PromotionDiscountType.Percentage,
                DiscountValue = 15m,
                MaxDiscountAmount = 300_000m,
                StartDate = today.AddDays(-2),
                EndDate = today.AddDays(10),
                MaxUsageCount = 10,
                IsActive = true
            });

            await WithUnitOfWorkAsync(async () =>
            {
                var entity = await _platformPromotionRepository.GetAsync(created.Id);
                entity.IncrementUsedCount(3);
                await _platformPromotionRepository.UpdateAsync(entity, autoSave: true);
            });

            var fetched = await _systemPromotionAppService.GetAsync(created.Id);
            fetched.UsedCount.ShouldBe(3);
            fetched.CanDelete.ShouldBeFalse();
            fetched.IsCodeAndTypeLocked.ShouldBeTrue();

            // Changing Code when UsedCount > 0 -> blocked
            var lockCodeEx = await Should.ThrowAsync<BusinessException>(() =>
                _systemPromotionAppService.UpdateAsync(created.Id, new CreateUpdateSystemPromotionDto
                {
                    Code = "LOCKED-BH-NEW",
                    Name = "Used Platform Deal",
                    DiscountType = PromotionDiscountType.Percentage,
                    DiscountValue = 15m,
                    StartDate = today.AddDays(-2),
                    EndDate = today.AddDays(10),
                    MaxUsageCount = 10,
                    IsActive = true
                }));
            lockCodeEx.Code.ShouldBe("BookingHotel:PromotionImmutableFieldWhenUsed");

            // Changing DiscountType when UsedCount > 0 -> blocked
            var lockTypeEx = await Should.ThrowAsync<BusinessException>(() =>
                _systemPromotionAppService.UpdateAsync(created.Id, new CreateUpdateSystemPromotionDto
                {
                    Code = "LOCKED-BH",
                    Name = "Used Platform Deal",
                    DiscountType = PromotionDiscountType.FixedAmount,
                    DiscountValue = 100_000m,
                    StartDate = today.AddDays(-2),
                    EndDate = today.AddDays(10),
                    MaxUsageCount = 10,
                    IsActive = true
                }));
            lockTypeEx.Code.ShouldBe("BookingHotel:PromotionImmutableFieldWhenUsed");

            // Reducing MaxUsageCount below UsedCount (3) -> blocked
            var maxUsageEx = await Should.ThrowAsync<BusinessException>(() =>
                _systemPromotionAppService.UpdateAsync(created.Id, new CreateUpdateSystemPromotionDto
                {
                    Code = "LOCKED-BH",
                    Name = "Used Platform Deal",
                    DiscountType = PromotionDiscountType.Percentage,
                    DiscountValue = 15m,
                    StartDate = today.AddDays(-2),
                    EndDate = today.AddDays(10),
                    MaxUsageCount = 2,
                    IsActive = true
                }));
            maxUsageEx.Code.ShouldBe("BookingHotel:PromotionMaxUsageBelowUsedCount");

            // Updating allowed fields when UsedCount > 0 -> succeeds
            var updatedAllowed = await _systemPromotionAppService.UpdateAsync(created.Id, new CreateUpdateSystemPromotionDto
            {
                Code = "LOCKED-BH",
                Name = "Used Platform Deal Extended",
                DiscountType = PromotionDiscountType.Percentage,
                DiscountValue = 18m,
                MaxDiscountAmount = 400_000m,
                StartDate = today.AddDays(-2),
                EndDate = today.AddDays(25),
                MaxUsageCount = 50,
                IsActive = true
            });
            updatedAllowed.Name.ShouldBe("Used Platform Deal Extended");
            updatedAllowed.DiscountValue.ShouldBe(18m);

            // Deleting when UsedCount > 0 -> blocked
            var deleteEx = await Should.ThrowAsync<BusinessException>(() =>
                _systemPromotionAppService.DeleteAsync(created.Id));
            deleteEx.Code.ShouldBe("BookingHotel:PromotionInUseCannotDelete");
        }
    }

    [Fact]
    public async Task Should_Enforce_Host_Only_Access_And_Permission_Matrix_F3()
    {
        var fakeTenantId = Guid.NewGuid();
        var today = _clock.Now.Date;

        // 1. Tenant context MUST be rejected with HostOnlyAccess
        using (_currentTenant.Change(fakeTenantId))
        {
            var listEx = await Should.ThrowAsync<BusinessException>(() =>
                _systemPromotionAppService.GetListAsync(new GetSystemPromotionsInput()));
            listEx.Code.ShouldBe("BookingHotel:HostOnlyAccess");

            var createEx = await Should.ThrowAsync<BusinessException>(() =>
                _systemPromotionAppService.CreateAsync(new CreateUpdateSystemPromotionDto
                {
                    Code = "TENANT-TRY",
                    Name = "Should Fail",
                    DiscountType = PromotionDiscountType.Percentage,
                    DiscountValue = 10m,
                    StartDate = today,
                    EndDate = today.AddDays(5),
                    IsActive = true
                }));
            createEx.Code.ShouldBe("BookingHotel:HostOnlyAccess");
        }

        // 2. Permission Matrix verification (F3): SystemAdmin Host has all 4 permissions,
        // while Host Customer and Tenant roles have NONE of them.
        var platformPerms = new[]
        {
            BookingHotelPermissions.PlatformPromotions.Default,
            BookingHotelPermissions.PlatformPromotions.Create,
            BookingHotelPermissions.PlatformPromotions.Edit,
            BookingHotelPermissions.PlatformPromotions.Delete
        };

        using (_currentTenant.Change(null))
        {
            foreach (var perm in platformPerms)
            {
                var sysAdminGrant = await _permissionManager.GetForRoleAsync(BookingHotelRoleConsts.SystemAdmin, perm);
                sysAdminGrant.IsGranted.ShouldBeTrue($"SystemAdmin must be granted {perm}");

                var customerGrant = await _permissionManager.GetForRoleAsync(BookingHotelRoleConsts.Customer, perm);
                customerGrant.IsGranted.ShouldBeFalse($"Host Customer must NOT be granted {perm}");

                var tenantAdminGrant = await _permissionManager.GetForRoleAsync(BookingHotelRoleConsts.TenantAdmin, perm);
                tenantAdminGrant.IsGranted.ShouldBeFalse($"TenantAdmin must NOT be granted {perm}");

                var managerGrant = await _permissionManager.GetForRoleAsync(BookingHotelRoleConsts.HotelManager, perm);
                managerGrant.IsGranted.ShouldBeFalse($"HotelManager must NOT be granted {perm}");

                var receptionistGrant = await _permissionManager.GetForRoleAsync(BookingHotelRoleConsts.Receptionist, perm);
                receptionistGrant.IsGranted.ShouldBeFalse($"Receptionist must NOT be granted {perm}");
            }
        }
    }
}
