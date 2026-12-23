using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Permissions;
using BookingHotel.Promotions;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;

namespace BookingHotel.SystemPromotions;

[RemoteService(IsEnabled = false)]
[Authorize(BookingHotelPermissions.PlatformPromotions.Default)]
public class SystemPromotionAppService : BookingHotelAppService, ISystemPromotionAppService
{
    private readonly IRepository<PlatformPromotion, Guid> _platformPromotionRepository;
    private readonly PromotionDomainService _promotionDomainService;

    public SystemPromotionAppService(
        IRepository<PlatformPromotion, Guid> platformPromotionRepository,
        PromotionDomainService promotionDomainService)
    {
        _platformPromotionRepository = platformPromotionRepository;
        _promotionDomainService = promotionDomainService;
    }

    public async Task<SystemPromotionListResultDto> GetListAsync(GetSystemPromotionsInput input)
    {
        EnsureHostOnly();
        input ??= new GetSystemPromotionsInput();

        var platformToday = GetPlatformToday();

        var allPromotions = (await _platformPromotionRepository.GetListAsync())
            .OrderByDescending(p => p.CreationTime)
            .ToList();

        var withStatus = allPromotions
            .Select(p => (Entity: p, Status: _promotionDomainService.ComputeStatus(p, platformToday)))
            .ToList();

        var summary = new SystemPromotionSummaryDto
        {
            TotalCount = withStatus.Count,
            ActiveCount = withStatus.Count(x => x.Status == PromotionStatus.Active),
            ScheduledCount = withStatus.Count(x => x.Status == PromotionStatus.Scheduled),
            InactiveOrExpiredCount = withStatus.Count(x =>
                x.Status == PromotionStatus.Paused ||
                x.Status == PromotionStatus.Expired ||
                x.Status == PromotionStatus.Exhausted)
        };

        IEnumerable<(PlatformPromotion Entity, PromotionStatus Status)> filtered = withStatus;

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

        return new SystemPromotionListResultDto
        {
            Summary = summary,
            TotalCount = totalFiltered,
            Items = pageItems.Select(x => MapDto(x.Entity, x.Status)).ToList()
        };
    }

    public async Task<SystemPromotionDto> GetAsync(Guid id)
    {
        EnsureHostOnly();

        var entity = await _platformPromotionRepository.GetAsync(id);
        var status = _promotionDomainService.ComputeStatus(entity, GetPlatformToday());
        return MapDto(entity, status);
    }

    [Authorize(BookingHotelPermissions.PlatformPromotions.Create)]
    public async Task<SystemPromotionDto> CreateAsync(CreateUpdateSystemPromotionDto input)
    {
        EnsureHostOnly();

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

        var duplicateExists = await _platformPromotionRepository.AnyAsync(p => p.Code == normalizedCode);
        if (duplicateExists)
        {
            throw new BusinessException("BookingHotel:PlatformPromotionCodeAlreadyExists")
                .WithData("Code", normalizedCode);
        }

        var entity = new PlatformPromotion(
            id: GuidGenerator.Create(),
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
            isActive: input.IsActive);

        await _platformPromotionRepository.InsertAsync(entity, autoSave: true);

        var status = _promotionDomainService.ComputeStatus(entity, GetPlatformToday());
        return MapDto(entity, status);
    }

    [Authorize(BookingHotelPermissions.PlatformPromotions.Edit)]
    public async Task<SystemPromotionDto> UpdateAsync(Guid id, CreateUpdateSystemPromotionDto input)
    {
        EnsureHostOnly();

        var entity = await _platformPromotionRepository.GetAsync(id);

        var normalizedCode = _promotionDomainService.NormalizeAndValidateCode(input.Code);
        var normalizedName = _promotionDomainService.NormalizeAndValidateName(input.Name);
        var normalizedDesc = _promotionDomainService.NormalizeDescription(input.Description);

        // Protect immutable fields when UsedCount > 0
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

        var duplicateExists = await _platformPromotionRepository.AnyAsync(p =>
            p.Code == normalizedCode &&
            p.Id != entity.Id);
        if (duplicateExists)
        {
            throw new BusinessException("BookingHotel:PlatformPromotionCodeAlreadyExists")
                .WithData("Code", normalizedCode);
        }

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
            isActive: input.IsActive);

        await _platformPromotionRepository.UpdateAsync(entity, autoSave: true);

        var status = _promotionDomainService.ComputeStatus(entity, GetPlatformToday());
        return MapDto(entity, status);
    }

    [Authorize(BookingHotelPermissions.PlatformPromotions.Edit)]
    public async Task<SystemPromotionDto> ToggleActiveAsync(Guid id)
    {
        EnsureHostOnly();

        var entity = await _platformPromotionRepository.GetAsync(id);
        entity.SetActive(!entity.IsActive);
        await _platformPromotionRepository.UpdateAsync(entity, autoSave: true);

        var status = _promotionDomainService.ComputeStatus(entity, GetPlatformToday());
        return MapDto(entity, status);
    }

    [Authorize(BookingHotelPermissions.PlatformPromotions.Delete)]
    public async Task DeleteAsync(Guid id)
    {
        EnsureHostOnly();

        var entity = await _platformPromotionRepository.GetAsync(id);
        entity.EnsureCanDelete();
        await _platformPromotionRepository.DeleteAsync(entity, autoSave: true);
    }

    private void EnsureHostOnly()
    {
        if (CurrentTenant.Id != null)
        {
            throw new BusinessException("BookingHotel:HostOnlyAccess");
        }
    }

    private DateTime GetPlatformToday()
    {
        return HotelTimeZoneHelper.GetHotelDate(Clock.Now, HotelTimeZoneHelper.DefaultTimeZoneId);
    }

    private static SystemPromotionDto MapDto(PlatformPromotion entity, PromotionStatus status)
    {
        return new SystemPromotionDto
        {
            Id = entity.Id,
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
            IsActive = entity.IsActive,
            ComputedStatus = status,
            CanDelete = entity.UsedCount == 0,
            IsCodeAndTypeLocked = entity.UsedCount > 0,
            CreationTime = entity.CreationTime,
            LastModificationTime = entity.LastModificationTime
        };
    }
}
