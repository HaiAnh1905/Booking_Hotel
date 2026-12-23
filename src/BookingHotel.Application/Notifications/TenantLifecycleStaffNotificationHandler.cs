using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities.Events;
using Volo.Abp.EventBus;
using Volo.Abp.TenantManagement;

namespace BookingHotel.Notifications;

/// <summary>
/// F1: Publishes TenantLifecycleChanged notifications to SystemAdmin when a Tenant is created or updated.
/// </summary>
public class TenantLifecycleStaffNotificationHandler :
    ILocalEventHandler<EntityCreatedEventData<Tenant>>,
    ILocalEventHandler<EntityUpdatedEventData<Tenant>>,
    ITransientDependency
{
    private readonly IStaffNotificationPublisher _publisher;

    public TenantLifecycleStaffNotificationHandler(IStaffNotificationPublisher publisher)
    {
        _publisher = publisher;
    }

    public Task HandleEventAsync(EntityCreatedEventData<Tenant> eventData)
    {
        var tenant = eventData.Entity;
        return _publisher.PublishAsync(new StaffNotificationPublishRequest
        {
            TargetRole = StaffNotificationTargetRole.SystemAdmin,
            Category = StaffNotificationCategory.SystemInfrastructure,
            EventType = StaffNotificationEventType.TenantLifecycleChanged,
            Severity = StaffNotificationSeverity.Info,
            Parameters = new Dictionary<string, string?>
            {
                ["tenantName"] = tenant.Name,
                ["action"] = "created / tạo mới"
            },
            ActionUrl = "/admin/tenants",
            RelatedEntityId = tenant.Id,
            DeduplicationKey = $"tenant-created:{tenant.Id}"
        });
    }

    public Task HandleEventAsync(EntityUpdatedEventData<Tenant> eventData)
    {
        var tenant = eventData.Entity;
        return _publisher.PublishAsync(new StaffNotificationPublishRequest
        {
            TargetRole = StaffNotificationTargetRole.SystemAdmin,
            Category = StaffNotificationCategory.SystemInfrastructure,
            EventType = StaffNotificationEventType.TenantLifecycleChanged,
            Severity = StaffNotificationSeverity.Info,
            Parameters = new Dictionary<string, string?>
            {
                ["tenantName"] = tenant.Name,
                ["action"] = "updated / cập nhật"
            },
            ActionUrl = "/admin/tenants",
            RelatedEntityId = tenant.Id
        });
    }
}
