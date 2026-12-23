using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.Notifications.Dtos;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.MultiTenancy;

namespace BookingHotel.Notifications;

[Authorize]
public class StaffNotificationAppService : BookingHotelAppService, IStaffNotificationAppService
{
    public const int RetentionWindowDays = 90;

    private readonly IRepository<StaffNotification, Guid> _notificationRepository;
    private readonly IRepository<StaffNotificationReadState, Guid> _readStateRepository;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<UserHotelAssignment, Guid> _assignmentRepository;
    private readonly StaffNotificationDomainService _domainService;

    public StaffNotificationAppService(
        IRepository<StaffNotification, Guid> notificationRepository,
        IRepository<StaffNotificationReadState, Guid> readStateRepository,
        IRepository<Hotel, Guid> hotelRepository,
        IRepository<UserHotelAssignment, Guid> assignmentRepository,
        StaffNotificationDomainService domainService)
    {
        _notificationRepository = notificationRepository;
        _readStateRepository = readStateRepository;
        _hotelRepository = hotelRepository;
        _assignmentRepository = assignmentRepository;
        _domainService = domainService;
    }

    public async Task<PagedResultDto<StaffNotificationDto>> GetListAsync(GetStaffNotificationsInputDto input)
    {
        var currentUserId = RequireCurrentUserId();
        var (scopedTenantId, scopedHotelId) = await ValidateRoleScopeAsync(input.TargetRole, input.HotelId);

        var notifications = await QueryScopedNotificationsAsync(
            input.TargetRole,
            scopedTenantId,
            scopedHotelId,
            currentUserId,
            input.Category,
            input.Severity);

        var notificationIds = notifications.Select(n => n.Id).ToList();
        var readStates = notificationIds.Count > 0
            ? await _readStateRepository.GetListAsync(r => r.UserId == currentUserId && notificationIds.Contains(r.NotificationId))
            : new List<StaffNotificationReadState>();
        var readById = readStates.ToDictionary(r => r.NotificationId, r => r.ReadAt);

        var mapped = notifications.Select(n =>
        {
            var isRead = readById.TryGetValue(n.Id, out var readAt);
            var parameters = _domainService.ParseParameters(n.ParametersJson);
            var title = _domainService.FormatTemplate(L[n.TitleKey].Value, parameters);
            var message = _domainService.FormatTemplate(L[n.MessageKey].Value, parameters);

            return new StaffNotificationDto
            {
                Id = n.Id,
                TenantId = n.TenantId,
                HotelId = n.HotelId,
                TargetRole = n.TargetRole,
                Category = n.Category,
                EventType = n.EventType,
                Severity = n.Severity,
                Title = title,
                Message = message,
                ActionUrl = n.ActionUrl,
                RelatedEntityId = n.RelatedEntityId,
                IsRead = isRead,
                ReadAt = isRead ? readAt : null,
                CreationTime = n.CreationTime
            };
        }).AsEnumerable();

        if (input.IsRead.HasValue)
        {
            mapped = mapped.Where(x => x.IsRead == input.IsRead.Value);
        }

        if (!string.IsNullOrWhiteSpace(input.Keyword))
        {
            var kw = input.Keyword.Trim();
            mapped = mapped.Where(x =>
                x.Title.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                x.Message.Contains(kw, StringComparison.OrdinalIgnoreCase));
        }

        var filteredList = mapped.ToList();
        var maxCount = Math.Clamp(input.MaxResultCount <= 0 ? 15 : input.MaxResultCount, 1, 100);
        var skipCount = Math.Max(0, input.SkipCount);
        var paged = filteredList.Skip(skipCount).Take(maxCount).ToList();

        return new PagedResultDto<StaffNotificationDto>(filteredList.Count, paged);
    }

    public async Task<StaffNotificationUnreadCountDto> GetUnreadCountAsync(
        StaffNotificationTargetRole targetRole,
        Guid? hotelId = null)
    {
        var currentUserId = RequireCurrentUserId();
        var (scopedTenantId, scopedHotelId) = await ValidateRoleScopeAsync(targetRole, hotelId);

        var notifications = await QueryScopedNotificationsAsync(
            targetRole,
            scopedTenantId,
            scopedHotelId,
            currentUserId,
            category: null,
            severity: null);

        if (notifications.Count == 0)
        {
            return new StaffNotificationUnreadCountDto { UnreadCount = 0, UrgentUnreadCount = 0 };
        }

        var ids = notifications.Select(n => n.Id).ToList();
        var readIds = (await _readStateRepository.GetListAsync(r =>
            r.UserId == currentUserId && ids.Contains(r.NotificationId)))
            .Select(r => r.NotificationId)
            .ToHashSet();

        var unread = notifications.Where(n => !readIds.Contains(n.Id)).ToList();
        return new StaffNotificationUnreadCountDto
        {
            UnreadCount = unread.Count,
            UrgentUnreadCount = unread.Count(n => n.Severity == StaffNotificationSeverity.Urgent)
        };
    }

    public async Task MarkAsReadAsync(Guid id)
    {
        var currentUserId = RequireCurrentUserId();
        var notification = await _notificationRepository.GetAsync(id);

        var (scopedTenantId, scopedHotelId) = await ValidateRoleScopeAsync(notification.TargetRole, notification.HotelId);

        if (notification.TenantId != scopedTenantId ||
            notification.HotelId != scopedHotelId ||
            (notification.TargetUserId.HasValue && notification.TargetUserId.Value != currentUserId))
        {
            throw new AbpAuthorizationException(L["StaffNotif:AccessDenied"]);
        }

        var alreadyRead = await _readStateRepository.AnyAsync(r =>
            r.NotificationId == id && r.UserId == currentUserId);

        if (!alreadyRead)
        {
            await _readStateRepository.InsertAsync(
                new StaffNotificationReadState(GuidGenerator.Create(), id, currentUserId, Clock.Now),
                autoSave: true);
        }
    }

    public async Task<int> MarkAllAsReadAsync(MarkAllStaffNotificationsReadInputDto input)
    {
        var currentUserId = RequireCurrentUserId();
        var (scopedTenantId, scopedHotelId) = await ValidateRoleScopeAsync(input.TargetRole, input.HotelId);

        var notifications = await QueryScopedNotificationsAsync(
            input.TargetRole,
            scopedTenantId,
            scopedHotelId,
            currentUserId,
            category: null,
            severity: null);

        if (notifications.Count == 0)
        {
            return 0;
        }

        var ids = notifications.Select(n => n.Id).ToList();
        var existingReadIds = (await _readStateRepository.GetListAsync(r =>
            r.UserId == currentUserId && ids.Contains(r.NotificationId)))
            .Select(r => r.NotificationId)
            .ToHashSet();

        var unreadIds = ids.Where(id => !existingReadIds.Contains(id)).ToList();
        if (unreadIds.Count == 0)
        {
            return 0;
        }

        var now = Clock.Now;
        var states = unreadIds
            .Select(nid => new StaffNotificationReadState(GuidGenerator.Create(), nid, currentUserId, now))
            .ToList();

        await _readStateRepository.InsertManyAsync(states, autoSave: true);
        return states.Count;
    }

    private Guid RequireCurrentUserId()
    {
        if (!CurrentUser.Id.HasValue || CurrentUser.Id.Value == Guid.Empty)
        {
            throw new AbpAuthorizationException();
        }

        return CurrentUser.Id.Value;
    }

    private async Task<List<StaffNotification>> QueryScopedNotificationsAsync(
        StaffNotificationTargetRole targetRole,
        Guid? tenantId,
        Guid? hotelId,
        Guid currentUserId,
        StaffNotificationCategory? category,
        StaffNotificationSeverity? severity)
    {
        var cutoff = Clock.Now.AddDays(-RetentionWindowDays);
        var query = await _notificationRepository.GetQueryableAsync();

        query = query.Where(n =>
            n.TargetRole == targetRole &&
            n.TenantId == tenantId &&
            n.HotelId == hotelId &&
            n.CreationTime >= cutoff &&
            (n.TargetUserId == null || n.TargetUserId == currentUserId) &&
            (n.ActorUserId == null || n.ActorUserId != currentUserId || n.TargetUserId == currentUserId));

        if (category.HasValue)
        {
            query = query.Where(n => n.Category == category.Value);
        }

        if (severity.HasValue)
        {
            query = query.Where(n => n.Severity == severity.Value);
        }

        return await AsyncExecuter.ToListAsync(
            query.OrderByDescending(n => n.CreationTime).Take(500));
    }

    private async Task<(Guid? TenantId, Guid? HotelId)> ValidateRoleScopeAsync(
        StaffNotificationTargetRole targetRole,
        Guid? hotelId)
    {
        var currentUserId = RequireCurrentUserId();
        var isHost = !CurrentTenant.Id.HasValue;
        var isHostSystemAdmin = isHost && (CurrentUser.IsInRole("SystemAdmin") || CurrentUser.IsInRole("admin"));
        var isTenantAdmin = !isHost && (CurrentUser.IsInRole("TenantAdmin") || CurrentUser.IsInRole("admin"));
        var isHotelManager = CurrentUser.IsInRole("HotelManager");
        var isReceptionist = CurrentUser.IsInRole("Receptionist");

        switch (targetRole)
        {
            case StaffNotificationTargetRole.SystemAdmin:
                if (!isHostSystemAdmin)
                {
                    throw new AbpAuthorizationException(L["StaffNotif:AccessDenied"]);
                }
                return (null, null);

            case StaffNotificationTargetRole.TenantAdmin:
                if (!isTenantAdmin && !isHostSystemAdmin)
                {
                    throw new AbpAuthorizationException(L["StaffNotif:AccessDenied"]);
                }
                if (!CurrentTenant.Id.HasValue)
                {
                    throw new AbpAuthorizationException(L["StaffNotif:AccessDenied"]);
                }
                return (CurrentTenant.Id, null);

            case StaffNotificationTargetRole.HotelManager:
                if (!isHotelManager && !isTenantAdmin && !isHostSystemAdmin)
                {
                    throw new AbpAuthorizationException(L["StaffNotif:AccessDenied"]);
                }
                return await ValidateHotelAccessAsync(hotelId, currentUserId, isHostSystemAdmin, isTenantAdmin);

            case StaffNotificationTargetRole.Receptionist:
                if (!isReceptionist && !isHotelManager && !isTenantAdmin && !isHostSystemAdmin)
                {
                    throw new AbpAuthorizationException(L["StaffNotif:AccessDenied"]);
                }
                return await ValidateHotelAccessAsync(hotelId, currentUserId, isHostSystemAdmin, isTenantAdmin);

            default:
                throw new AbpAuthorizationException(L["StaffNotif:AccessDenied"]);
        }
    }

    private async Task<(Guid? TenantId, Guid? HotelId)> ValidateHotelAccessAsync(
        Guid? hotelId,
        Guid currentUserId,
        bool isHostSystemAdmin,
        bool isTenantAdmin)
    {
        if (!hotelId.HasValue || hotelId.Value == Guid.Empty)
        {
            throw new UserFriendlyException(L["StaffNotif:HotelRequired"]);
        }

        // F3: Host SystemAdmin supporting a Tenant's hotel portal resolves hotel.TenantId with IMultiTenant disabled
        if (isHostSystemAdmin)
        {
            using (DataFilter.Disable<IMultiTenant>())
            {
                var hostHotel = await _hotelRepository.FindAsync(hotelId.Value);
                if (hostHotel == null)
                {
                    throw new AbpAuthorizationException(L["StaffNotif:AccessDenied"]);
                }
                return (hostHotel.TenantId, hostHotel.Id);
            }
        }

        var hotel = await _hotelRepository.FindAsync(hotelId.Value);
        if (hotel == null || hotel.TenantId != CurrentTenant.Id)
        {
            throw new AbpAuthorizationException(L["StaffNotif:AccessDenied"]);
        }

        if (isTenantAdmin)
        {
            return (hotel.TenantId, hotel.Id);
        }

        var hasAssignment = await _assignmentRepository.AnyAsync(a =>
            a.UserId == currentUserId &&
            a.HotelId == hotel.Id &&
            a.IsActive);

        if (!hasAssignment)
        {
            throw new AbpAuthorizationException(L["StaffNotif:AccessDenied"]);
        }

        return (hotel.TenantId, hotel.Id);
    }
}
