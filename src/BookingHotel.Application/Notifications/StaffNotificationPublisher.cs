using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BookingHotel.Realtime;
using Microsoft.Extensions.Logging;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Uow;

namespace BookingHotel.Notifications;

public class StaffNotificationPublisher : IStaffNotificationPublisher, ITransientDependency
{
    private readonly IRepository<StaffNotification, Guid> _notificationRepository;
    private readonly StaffNotificationDomainService _domainService;
    private readonly IGuidGenerator _guidGenerator;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly ILogger<StaffNotificationPublisher> _logger;
    private readonly IRealtimeEventPublisher? _realtimePublisher;

    public StaffNotificationPublisher(
        IRepository<StaffNotification, Guid> notificationRepository,
        StaffNotificationDomainService domainService,
        IGuidGenerator guidGenerator,
        IUnitOfWorkManager unitOfWorkManager,
        ILogger<StaffNotificationPublisher> logger,
        IRealtimeEventPublisher? realtimePublisher = null)
    {
        _notificationRepository = notificationRepository;
        _domainService = domainService;
        _guidGenerator = guidGenerator;
        _unitOfWorkManager = unitOfWorkManager;
        _logger = logger;
        _realtimePublisher = realtimePublisher;
    }

    public async Task PublishAsync(StaffNotificationPublishRequest request)
    {
        if (request == null)
        {
            return;
        }

        try
        {
            var entity = _domainService.BuildNotification(_guidGenerator.Create(), request);

            using var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false);

            if (!string.IsNullOrWhiteSpace(entity.DeduplicationKey))
            {
                var exists = await _notificationRepository.AnyAsync(x => x.DeduplicationKey == entity.DeduplicationKey);
                if (exists)
                {
                    await uow.CompleteAsync();
                    return;
                }
            }

            await _notificationRepository.InsertAsync(entity, autoSave: true);
            await uow.CompleteAsync();

            if (_realtimePublisher != null)
            {
                await DispatchRealtimeNotificationAsync(entity);
            }
        }
        catch (Exception ex)
        {
            // BR-005: Non-blocking resilience — never fail or rollback primary business transactions
            _logger.LogWarning(
                ex,
                "Failed to publish staff notification. TargetRole={TargetRole}, EventType={EventType}, DedupKey={DedupKey}",
                request.TargetRole,
                request.EventType,
                request.DeduplicationKey);
        }
    }

    private Task DispatchRealtimeNotificationAsync(StaffNotification entity)
    {
        var message = new RealtimeEventMessage
        {
            EventType = RealtimeEventType.StaffNotificationCreated,
            Module = RealtimeModules.Notifications,
            TenantId = entity.TenantId,
            HotelId = entity.HotelId,
            EntityId = entity.Id,
            TargetRole = entity.TargetRole.ToString(),
            ActorUserId = entity.ActorUserId,
            Action = entity.EventType.ToString(),
            Metadata = new Dictionary<string, string>
            {
                ["severity"] = entity.Severity.ToString(),
                ["category"] = entity.Category.ToString()
            }
        };

        if (entity.TargetUserId.HasValue && entity.TargetUserId.Value != Guid.Empty)
        {
            return _realtimePublisher!.PublishToUserAsync(entity.TargetUserId.Value, message);
        }

        if (entity.TargetRole == StaffNotificationTargetRole.SystemAdmin)
        {
            return _realtimePublisher!.PublishToHostAsync(message);
        }

        if (entity.TargetRole == StaffNotificationTargetRole.TenantAdmin && entity.TenantId.HasValue)
        {
            return _realtimePublisher!.PublishToRoleInTenantAsync("TenantAdmin", entity.TenantId.Value, message);
        }

        if (entity.HotelId.HasValue)
        {
            return _realtimePublisher!.PublishToRoleInHotelAsync(entity.TargetRole.ToString(), entity.HotelId.Value, message);
        }

        return Task.CompletedTask;
    }
}
