using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Notifications;
using BookingHotel.Realtime;
using BookingHotel.Permissions;
using BookingHotel.Rooms;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Services;
using Volo.Abp.Domain.Repositories;

namespace BookingHotel.TenantRates;

[RemoteService(IsEnabled = false)]
[Authorize(BookingHotelPermissions.Hotels.ManageBranches)]
public class TenantRatePlanAppService : BookingHotelAppService, ITenantRatePlanAppService
{
    private readonly IRepository<RatePlan, Guid> _ratePlanRepository;
    private readonly IRepository<HotelRatePlan, Guid> _hotelRatePlanRepository;
    private readonly IStaffNotificationPublisher? _staffNotificationPublisher;

    public TenantRatePlanAppService(
        IRepository<RatePlan, Guid> ratePlanRepository,
        IRepository<HotelRatePlan, Guid> hotelRatePlanRepository,
        IStaffNotificationPublisher? staffNotificationPublisher = null)
    {
        _ratePlanRepository = ratePlanRepository;
        _hotelRatePlanRepository = hotelRatePlanRepository;
        _staffNotificationPublisher = staffNotificationPublisher;
    }

    public async Task<List<RatePlanDto>> GetListAsync()
    {
        var plans = await _ratePlanRepository.GetListAsync();
        var planIds = plans.Select(p => p.Id).ToList();
        var mappingsByPlan = planIds.Count > 0
            ? (await _hotelRatePlanRepository.GetListAsync(hp => planIds.Contains(hp.RatePlanId)))
                .GroupBy(hp => hp.RatePlanId)
                .ToDictionary(g => g.Key, g => g.ToList())
            : new Dictionary<Guid, List<HotelRatePlan>>();

        return plans
            .OrderBy(p => p.CreationTime)
            .Select(p => MapToDto(p, mappingsByPlan.GetValueOrDefault(p.Id)))
            .ToList();
    }

    public async Task<RatePlanDto> GetAsync(Guid id)
    {
        var plan = await _ratePlanRepository.GetAsync(id);
        var mappings = await _hotelRatePlanRepository.GetListAsync(hp => hp.RatePlanId == id);
        return MapToDto(plan, mappings);
    }

    public async Task<RatePlanDto> CreateAsync(CreateUpdateRatePlanDto input)
    {
        var cleanCode = input.Code.Trim().ToUpperInvariant();

        var exists = await _ratePlanRepository.AnyAsync(p => p.Code == cleanCode);
        if (exists)
        {
            throw new BusinessException("BookingHotel:DuplicateRatePlanCode")
                .WithData("Code", cleanCode);
        }

        var cutoffHours = input.IsRefundable ? Math.Max(0, input.CancellationCutoffHours) : 0;

        var plan = new RatePlan(
            GuidGenerator.Create(),
            input.Name.Trim(),
            cleanCode,
            input.Description?.Trim() ?? string.Empty,
            input.IsRefundable,
            input.IncludesBreakfast,
            cutoffHours,
            input.DefaultPriceAdjustmentPercent,
            CurrentTenant.Id
        );

        await _ratePlanRepository.InsertAsync(plan);
        await PublishTenantRealtimeAsync(RealtimeEventType.RatePlanUpdated, RealtimeModules.Pricing, plan.Id, "Created");
        return MapToDto(plan);
    }

    public async Task<RatePlanDto> UpdateAsync(Guid id, CreateUpdateRatePlanDto input)
    {
        var plan = await _ratePlanRepository.GetAsync(id);
        var cleanCode = input.Code.Trim().ToUpperInvariant();

        var exists = await _ratePlanRepository.AnyAsync(p => p.Code == cleanCode && p.Id != id);
        if (exists)
        {
            throw new BusinessException("BookingHotel:DuplicateRatePlanCode")
                .WithData("Code", cleanCode);
        }

        plan.Name = input.Name.Trim();
        plan.Code = cleanCode;
        plan.Description = input.Description?.Trim() ?? string.Empty;
        plan.IsRefundable = input.IsRefundable;
        plan.IncludesBreakfast = input.IncludesBreakfast;
        plan.CancellationCutoffHours = input.IsRefundable ? Math.Max(0, input.CancellationCutoffHours) : 0;
        plan.DefaultPriceAdjustmentPercent = input.DefaultPriceAdjustmentPercent;

        await _ratePlanRepository.UpdateAsync(plan);

        if (_staffNotificationPublisher != null)
        {
            await _staffNotificationPublisher.PublishAsync(new StaffNotificationPublishRequest
            {
                TargetRole = StaffNotificationTargetRole.TenantAdmin,
                TenantId = CurrentTenant.Id,
                ActorUserId = CurrentUser.Id,
                Category = StaffNotificationCategory.HotelOperations,
                EventType = StaffNotificationEventType.RatePlanPolicyChanged,
                Severity = StaffNotificationSeverity.Info,
                Parameters = new Dictionary<string, string?>
                {
                    ["ratePlanName"] = plan.Name,
                    ["ratePlanCode"] = plan.Code,
                    ["action"] = "updated / cập nhật"
                },
                ActionUrl = "/tenant/rate-plans",
                RelatedEntityId = plan.Id
            });
        }

        await PublishTenantRealtimeAsync(RealtimeEventType.RatePlanUpdated, RealtimeModules.Pricing, plan.Id, "Updated");

        return MapToDto(plan);
    }

    public async Task DeleteAsync(Guid id)
    {
        var plan = await _ratePlanRepository.GetAsync(id);

        // Tự động tắt mở bán tại tất cả chi nhánh để ngắt nhận booking mới
        var hotelPlans = await _hotelRatePlanRepository.GetListAsync(hp => hp.RatePlanId == id);
        foreach (var hp in hotelPlans)
        {
            hp.IsActive = false;
            await _hotelRatePlanRepository.UpdateAsync(hp);
        }

        await _ratePlanRepository.DeleteAsync(plan);
        await PublishTenantRealtimeAsync(RealtimeEventType.RatePlanUpdated, RealtimeModules.Pricing, plan.Id, "Deleted");

        if (_staffNotificationPublisher != null)
        {
            await _staffNotificationPublisher.PublishAsync(new StaffNotificationPublishRequest
            {
                TargetRole = StaffNotificationTargetRole.TenantAdmin,
                TenantId = CurrentTenant.Id,
                ActorUserId = CurrentUser.Id,
                Category = StaffNotificationCategory.HotelOperations,
                EventType = StaffNotificationEventType.RatePlanPolicyChanged,
                Severity = StaffNotificationSeverity.Warning,
                Parameters = new Dictionary<string, string?>
                {
                    ["ratePlanName"] = plan.Name,
                    ["ratePlanCode"] = plan.Code,
                    ["action"] = "deactivated & deleted / ngừng mở bán"
                },
                ActionUrl = "/tenant/rate-plans",
                RelatedEntityId = plan.Id
            });
        }
    }

    private static RatePlanDto MapToDto(RatePlan plan, IReadOnlyList<HotelRatePlan>? mappings = null)
    {
        var linkedHotelsCount = mappings?.Select(m => m.HotelId).Distinct().Count() ?? 0;
        var linkedRoomTypesCount = mappings?.Select(m => m.RoomTypeId).Distinct().Count() ?? 0;
        var activeMappingsCount = mappings?.Count(m => m.IsActive) ?? 0;

        return new RatePlanDto
        {
            Id = plan.Id,
            Name = plan.Name,
            Code = plan.Code,
            Description = plan.Description,
            IsRefundable = plan.IsRefundable,
            IncludesBreakfast = plan.IncludesBreakfast,
            CancellationCutoffHours = plan.CancellationCutoffHours,
            DefaultPriceAdjustmentPercent = plan.DefaultPriceAdjustmentPercent,
            LinkedHotelsCount = linkedHotelsCount,
            LinkedRoomTypesCount = linkedRoomTypesCount,
            ActiveMappingsCount = activeMappingsCount,
            CreationTime = plan.CreationTime,
            CreatorId = plan.CreatorId,
            LastModificationTime = plan.LastModificationTime,
            LastModifierId = plan.LastModifierId,
            IsDeleted = plan.IsDeleted,
            DeleterId = plan.DeleterId,
            DeletionTime = plan.DeletionTime
        };
    }
}
