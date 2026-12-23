using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.Permissions;
using BookingHotel.Promotions;
using BookingHotel.Rooms;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace BookingHotel.Manager.Promotions;

[RemoteService(IsEnabled = false)]
[Authorize(BookingHotelPermissions.Rooms.SetRates)]
public class ManagerPromotionAppService : ManagerAppServiceBase, IManagerPromotionAppService
{
    private readonly IRepository<Promotion, Guid> _promotionRepository;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<RoomType, Guid> _roomTypeRepository;
    private readonly IRepository<RatePlan, Guid> _ratePlanRepository;
    private readonly IRepository<HotelRatePlan, Guid> _hotelRatePlanRepository;
    private readonly PromotionDomainService _promotionDomainService;

    public ManagerPromotionAppService(
        IRepository<UserHotelAssignment, Guid> userHotelAssignmentRepository,
        IRepository<Promotion, Guid> promotionRepository,
        IRepository<Hotel, Guid> hotelRepository,
        IRepository<RoomType, Guid> roomTypeRepository,
        IRepository<RatePlan, Guid> ratePlanRepository,
        IRepository<HotelRatePlan, Guid> hotelRatePlanRepository,
        PromotionDomainService promotionDomainService)
        : base(userHotelAssignmentRepository)
    {
        _promotionRepository = promotionRepository;
        _hotelRepository = hotelRepository;
        _roomTypeRepository = roomTypeRepository;
        _ratePlanRepository = ratePlanRepository;
        _hotelRatePlanRepository = hotelRatePlanRepository;
        _promotionDomainService = promotionDomainService;
    }

    public async Task<ManagerPromotionListResultDto> GetListAsync(GetManagerPromotionsInput input)
    {
        await CheckHotelManagerAccessAsync(input.HotelId);

        var hotel = await _hotelRepository.FindAsync(input.HotelId)
            ?? throw new EntityNotFoundException(typeof(Hotel), input.HotelId);
        var hotelToday = HotelTimeZoneHelper.GetHotelNow(Clock.Now, hotel.TimeZoneId).Date;

        var allPromotions = (await _promotionRepository.GetListAsync(p => p.HotelId == input.HotelId))
            .OrderByDescending(p => p.CreationTime)
            .ToList();

        var withStatus = allPromotions
            .Select(p => (Entity: p, Status: _promotionDomainService.ComputeStatus(p, hotelToday)))
            .ToList();

        var summary = new ManagerPromotionSummaryDto
        {
            TotalCount = withStatus.Count,
            ActiveCount = withStatus.Count(x => x.Status == PromotionStatus.Active),
            ScheduledCount = withStatus.Count(x => x.Status == PromotionStatus.Scheduled),
            InactiveOrExpiredCount = withStatus.Count(x =>
                x.Status == PromotionStatus.Paused ||
                x.Status == PromotionStatus.Expired ||
                x.Status == PromotionStatus.Exhausted)
        };

        IEnumerable<(Promotion Entity, PromotionStatus Status)> filtered = withStatus;

        if (!string.IsNullOrWhiteSpace(input.Filter))
        {
            var term = input.Filter.Trim();
            filtered = filtered.Where(x =>
                x.Entity.Code.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Entity.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(x.Entity.Description) &&
                 x.Entity.Description.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        if (input.Status.HasValue)
        {
            filtered = filtered.Where(x => x.Status == input.Status.Value);
        }

        if (input.DiscountType.HasValue)
        {
            filtered = filtered.Where(x => x.Entity.DiscountType == input.DiscountType.Value);
        }

        var filteredList = filtered.ToList();
        var totalFiltered = filteredList.Count;
        var skip = Math.Max(0, input.SkipCount);
        var take = input.MaxResultCount <= 0 ? 10 : Math.Min(100, input.MaxResultCount);
        var pageItems = filteredList.Skip(skip).Take(take).ToList();

        var roomTypeNames = (await _roomTypeRepository.GetListAsync(rt => rt.HotelId == input.HotelId))
            .ToDictionary(rt => rt.Id, rt => rt.Name);
        var ratePlanNames = (await _ratePlanRepository.GetListAsync())
            .ToDictionary(rp => rp.Id, rp => rp.Name);

        return new ManagerPromotionListResultDto
        {
            Summary = summary,
            TotalCount = totalFiltered,
            Items = pageItems
                .Select(x => MapDto(x.Entity, x.Status, roomTypeNames, ratePlanNames))
                .ToList()
        };
    }

    public async Task<ManagerPromotionDto> GetAsync(Guid id)
    {
        var entity = await _promotionRepository.GetAsync(id);
        await CheckHotelManagerAccessAsync(entity.HotelId);

        var hotel = await _hotelRepository.FindAsync(entity.HotelId);
        var hotelToday = HotelTimeZoneHelper.GetHotelNow(Clock.Now, hotel?.TimeZoneId).Date;
        var status = _promotionDomainService.ComputeStatus(entity, hotelToday);

        return await MapSingleDtoAsync(entity, status);
    }

    public async Task<PromotionScopeOptionsDto> GetScopeOptionsAsync(Guid hotelId)
    {
        await CheckHotelManagerAccessAsync(hotelId);

        _ = await _hotelRepository.FindAsync(hotelId)
            ?? throw new EntityNotFoundException(typeof(Hotel), hotelId);

        var roomTypes = (await _roomTypeRepository.GetListAsync(rt => rt.HotelId == hotelId))
            .OrderBy(rt => rt.Name)
            .Select(rt => new PromotionScopeOptionItemDto
            {
                Id = rt.Id,
                Name = rt.Name
            })
            .ToList();

        var linkedRatePlanIds = (await _hotelRatePlanRepository.GetListAsync(hrp => hrp.HotelId == hotelId && hrp.IsActive))
            .Select(hrp => hrp.RatePlanId)
            .Distinct()
            .ToHashSet();

        var allRatePlans = await _ratePlanRepository.GetListAsync();
        var activeRatePlans = linkedRatePlanIds.Count > 0
            ? allRatePlans.Where(rp => linkedRatePlanIds.Contains(rp.Id)).ToList()
            : allRatePlans;

        var ratePlans = activeRatePlans
            .OrderBy(rp => rp.Name)
            .Select(rp => new PromotionScopeOptionItemDto
            {
                Id = rp.Id,
                Name = rp.Name,
                Code = rp.Code
            })
            .ToList();

        return new PromotionScopeOptionsDto
        {
            RoomTypes = roomTypes,
            RatePlans = ratePlans
        };
    }

    public async Task<ManagerPromotionDto> CreateAsync(CreateUpdatePromotionDto input)
    {
        await CheckHotelManagerAccessAsync(input.HotelId);

        var hotel = await _hotelRepository.FindAsync(input.HotelId)
            ?? throw new EntityNotFoundException(typeof(Hotel), input.HotelId);

        var normalizedCode = _promotionDomainService.NormalizeAndValidateCode(input.Code);
        var normalizedName = _promotionDomainService.NormalizeAndValidateName(input.Name);
        var normalizedDesc = _promotionDomainService.NormalizeDescription(input.Description);

        _promotionDomainService.ValidateRules(
            input.DiscountType,
            input.DiscountValue,
            input.MaxDiscountAmount,
            input.StartDate,
            input.EndDate,
            input.MinOrderAmount,
            input.MinNights,
            input.MaxUsageCount,
            input.MaxUsagePerCustomer,
            currentUsedCount: 0);

        var duplicateExists = await _promotionRepository.AnyAsync(p =>
            p.HotelId == input.HotelId &&
            p.Code == normalizedCode);
        if (duplicateExists)
        {
            throw new BusinessException("BookingHotel:PromotionCodeAlreadyExists")
                .WithData("Code", normalizedCode);
        }

        await ValidateScopeTargetsAsync(input.HotelId, input.ScopeType, input.TargetIds);
        var targetIdsJson = _promotionDomainService.SerializeTargetIds(input.ScopeType, input.TargetIds);

        var entity = new Promotion(
            id: GuidGenerator.Create(),
            tenantId: hotel.TenantId,
            hotelId: input.HotelId,
            code: normalizedCode,
            name: normalizedName,
            description: normalizedDesc,
            discountType: input.DiscountType,
            discountValue: input.DiscountValue,
            maxDiscountAmount: input.MaxDiscountAmount,
            startDate: input.StartDate,
            endDate: input.EndDate,
            minOrderAmount: input.MinOrderAmount,
            minNights: input.MinNights,
            maxUsageCount: input.MaxUsageCount,
            maxUsagePerCustomer: input.MaxUsagePerCustomer,
            scopeType: input.ScopeType,
            targetIdsJson: targetIdsJson,
            isActive: input.IsActive);

        await _promotionRepository.InsertAsync(entity, autoSave: true);

        var hotelToday = HotelTimeZoneHelper.GetHotelNow(Clock.Now, hotel.TimeZoneId).Date;
        var status = _promotionDomainService.ComputeStatus(entity, hotelToday);
        return await MapSingleDtoAsync(entity, status);
    }

    public async Task<ManagerPromotionDto> UpdateAsync(Guid id, CreateUpdatePromotionDto input)
    {
        var entity = await _promotionRepository.GetAsync(id);
        await CheckHotelManagerAccessAsync(entity.HotelId);

        if (input.HotelId != Guid.Empty && input.HotelId != entity.HotelId)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }

        var hotel = await _hotelRepository.FindAsync(entity.HotelId)
            ?? throw new EntityNotFoundException(typeof(Hotel), entity.HotelId);

        var normalizedCode = _promotionDomainService.NormalizeAndValidateCode(input.Code);
        var normalizedName = _promotionDomainService.NormalizeAndValidateName(input.Name);
        var normalizedDesc = _promotionDomainService.NormalizeDescription(input.Description);

        // Enforce Q3: immutable Code & DiscountType when UsedCount > 0
        if (entity.UsedCount > 0 &&
            (!string.Equals(entity.Code, normalizedCode, StringComparison.OrdinalIgnoreCase) ||
             entity.DiscountType != input.DiscountType))
        {
            throw new BusinessException("BookingHotel:PromotionImmutableFieldWhenUsed");
        }

        _promotionDomainService.ValidateRules(
            input.DiscountType,
            input.DiscountValue,
            input.MaxDiscountAmount,
            input.StartDate,
            input.EndDate,
            input.MinOrderAmount,
            input.MinNights,
            input.MaxUsageCount,
            input.MaxUsagePerCustomer,
            currentUsedCount: entity.UsedCount);

        var duplicateExists = await _promotionRepository.AnyAsync(p =>
            p.HotelId == entity.HotelId &&
            p.Code == normalizedCode &&
            p.Id != entity.Id);
        if (duplicateExists)
        {
            throw new BusinessException("BookingHotel:PromotionCodeAlreadyExists")
                .WithData("Code", normalizedCode);
        }

        await ValidateScopeTargetsAsync(entity.HotelId, input.ScopeType, input.TargetIds);
        var targetIdsJson = _promotionDomainService.SerializeTargetIds(input.ScopeType, input.TargetIds);

        entity.UpdateDetails(
            code: normalizedCode,
            name: normalizedName,
            description: normalizedDesc,
            discountType: input.DiscountType,
            discountValue: input.DiscountValue,
            maxDiscountAmount: input.MaxDiscountAmount,
            startDate: input.StartDate,
            endDate: input.EndDate,
            minOrderAmount: input.MinOrderAmount,
            minNights: input.MinNights,
            maxUsageCount: input.MaxUsageCount,
            maxUsagePerCustomer: input.MaxUsagePerCustomer,
            scopeType: input.ScopeType,
            targetIdsJson: targetIdsJson,
            isActive: input.IsActive);

        await _promotionRepository.UpdateAsync(entity, autoSave: true);

        var hotelToday = HotelTimeZoneHelper.GetHotelNow(Clock.Now, hotel.TimeZoneId).Date;
        var status = _promotionDomainService.ComputeStatus(entity, hotelToday);
        return await MapSingleDtoAsync(entity, status);
    }

    public async Task<ManagerPromotionDto> ToggleActiveAsync(Guid id)
    {
        var entity = await _promotionRepository.GetAsync(id);
        await CheckHotelManagerAccessAsync(entity.HotelId);

        entity.SetActive(!entity.IsActive);
        await _promotionRepository.UpdateAsync(entity, autoSave: true);

        var hotel = await _hotelRepository.FindAsync(entity.HotelId);
        var hotelToday = HotelTimeZoneHelper.GetHotelNow(Clock.Now, hotel?.TimeZoneId).Date;
        var status = _promotionDomainService.ComputeStatus(entity, hotelToday);
        return await MapSingleDtoAsync(entity, status);
    }

    public async Task DeleteAsync(Guid id)
    {
        var entity = await _promotionRepository.GetAsync(id);
        await CheckHotelManagerAccessAsync(entity.HotelId);

        entity.EnsureCanDelete();
        await _promotionRepository.DeleteAsync(entity, autoSave: true);
    }

    private async Task ValidateScopeTargetsAsync(Guid hotelId, PromotionScopeType scopeType, List<Guid>? targetIds)
    {
        if (!Enum.IsDefined(typeof(PromotionScopeType), scopeType))
        {
            throw new BusinessException("BookingHotel:PromotionInvalidScopeTargets");
        }

        if (scopeType == PromotionScopeType.AllRooms)
        {
            return;
        }

        var distinctIds = (targetIds ?? new List<Guid>())
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        if (distinctIds.Count == 0)
        {
            throw new BusinessException("BookingHotel:PromotionScopeTargetsRequired");
        }

        if (scopeType == PromotionScopeType.SpecificRoomTypes)
        {
            var validCount = await _roomTypeRepository.CountAsync(rt =>
                rt.HotelId == hotelId && distinctIds.Contains(rt.Id));
            if (validCount != distinctIds.Count)
            {
                throw new BusinessException("BookingHotel:PromotionInvalidScopeTargets");
            }
        }
        else if (scopeType == PromotionScopeType.SpecificRatePlans)
        {
            var validCount = await _ratePlanRepository.CountAsync(rp => distinctIds.Contains(rp.Id));
            if (validCount != distinctIds.Count)
            {
                throw new BusinessException("BookingHotel:PromotionInvalidScopeTargets");
            }
        }
    }

    private async Task<ManagerPromotionDto> MapSingleDtoAsync(Promotion entity, PromotionStatus status)
    {
        var roomTypeNames = entity.ScopeType == PromotionScopeType.SpecificRoomTypes
            ? (await _roomTypeRepository.GetListAsync(rt => rt.HotelId == entity.HotelId))
                .ToDictionary(rt => rt.Id, rt => rt.Name)
            : new Dictionary<Guid, string>();

        var ratePlanNames = entity.ScopeType == PromotionScopeType.SpecificRatePlans
            ? (await _ratePlanRepository.GetListAsync())
                .ToDictionary(rp => rp.Id, rp => rp.Name)
            : new Dictionary<Guid, string>();

        return MapDto(entity, status, roomTypeNames, ratePlanNames);
    }

    private ManagerPromotionDto MapDto(
        Promotion entity,
        PromotionStatus status,
        Dictionary<Guid, string> roomTypeNames,
        Dictionary<Guid, string> ratePlanNames)
    {
        var targetIds = _promotionDomainService.ParseTargetIds(entity.TargetIdsJson);
        var targetNames = new List<string>();

        if (entity.ScopeType == PromotionScopeType.SpecificRoomTypes)
        {
            foreach (var tid in targetIds)
            {
                if (roomTypeNames.TryGetValue(tid, out var name))
                {
                    targetNames.Add(name);
                }
            }
        }
        else if (entity.ScopeType == PromotionScopeType.SpecificRatePlans)
        {
            foreach (var tid in targetIds)
            {
                if (ratePlanNames.TryGetValue(tid, out var name))
                {
                    targetNames.Add(name);
                }
            }
        }

        return new ManagerPromotionDto
        {
            Id = entity.Id,
            HotelId = entity.HotelId,
            Code = entity.Code,
            Name = entity.Name,
            Description = entity.Description,
            DiscountType = entity.DiscountType,
            DiscountValue = entity.DiscountValue,
            MaxDiscountAmount = entity.MaxDiscountAmount,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            MinOrderAmount = entity.MinOrderAmount,
            MinNights = entity.MinNights,
            MaxUsageCount = entity.MaxUsageCount,
            MaxUsagePerCustomer = entity.MaxUsagePerCustomer,
            UsedCount = entity.UsedCount,
            ScopeType = entity.ScopeType,
            TargetIds = targetIds,
            TargetNames = targetNames,
            IsActive = entity.IsActive,
            ComputedStatus = status,
            CanDelete = entity.UsedCount == 0,
            IsCodeAndTypeLocked = entity.UsedCount > 0,
            CreationTime = entity.CreationTime,
            LastModificationTime = entity.LastModificationTime
        };
    }
}
