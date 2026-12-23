using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Approvals.Dtos;
using BookingHotel.Bookings;
using BookingHotel.Folios;
using BookingHotel.Identity;
using BookingHotel.Notifications;
using BookingHotel.Permissions;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace BookingHotel.Approvals;

[RemoteService(IsEnabled = false)]
[Authorize(BookingHotelPermissions.Bookings.Default)]
public class OperationalApprovalAppService : ApplicationService, IOperationalApprovalAppService
{
    private readonly IRepository<OperationalApprovalTicket, Guid> _ticketRepository;
    private readonly IRepository<UserHotelAssignment, Guid> _assignmentRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly FolioSyncService? _folioSyncService;
    private readonly NoShowProcessingService? _noShowProcessingService;
    private readonly IStaffNotificationPublisher? _staffNotificationPublisher;

    public OperationalApprovalAppService(
        IRepository<OperationalApprovalTicket, Guid> ticketRepository,
        IRepository<UserHotelAssignment, Guid> assignmentRepository,
        IRepository<Booking, Guid> bookingRepository,
        FolioSyncService? folioSyncService = null,
        NoShowProcessingService? noShowProcessingService = null,
        IStaffNotificationPublisher? staffNotificationPublisher = null)
    {
        _ticketRepository = ticketRepository;
        _assignmentRepository = assignmentRepository;
        _bookingRepository = bookingRepository;
        _folioSyncService = folioSyncService;
        _noShowProcessingService = noShowProcessingService;
        _staffNotificationPublisher = staffNotificationPublisher;
    }

    public virtual async Task<PagedResultDto<OperationalApprovalTicketDto>> GetListAsync(GetApprovalTicketListDto input)
    {
        var query = await _ticketRepository.GetQueryableAsync();

        if (input.HotelId.HasValue)
        {
            query = query.Where(t => t.HotelId == input.HotelId.Value);
        }
        else if (CurrentUser.IsInRole(BookingHotelRoleConsts.HotelManager) || CurrentUser.IsInRole(BookingHotelRoleConsts.Receptionist))
        {
            // Scoping: Nếu là Hotel Manager hoặc Receptionist không chỉ định hotelId, chỉ lấy các khách sạn họ được phân công
            var userId = CurrentUser.GetId();
            var assignments = await _assignmentRepository.GetListAsync(a => a.UserId == userId && a.IsActive);
            var assignedHotelIds = assignments.Select(a => a.HotelId).ToList();

            query = query.Where(t => assignedHotelIds.Contains(t.HotelId));
        }

        if (input.Status.HasValue)
        {
            query = query.Where(t => t.Status == input.Status.Value);
        }

        if (input.TicketType.HasValue)
        {
            query = query.Where(t => t.TicketType == input.TicketType.Value);
        }

        var totalCount = await AsyncExecuter.CountAsync(query);

        var pagedQuery = query
            .OrderByDescending(t => t.CreationTime)
            .Skip(input.SkipCount)
            .Take(input.MaxResultCount);

        var items = await AsyncExecuter.ToListAsync(pagedQuery);
        var bookingIds = items.Where(t => t.BookingId.HasValue).Select(t => t.BookingId!.Value).Distinct().ToList();
        var bookingCodeMap = bookingIds.Count > 0
            ? (await _bookingRepository.GetListAsync(b => bookingIds.Contains(b.Id))).ToDictionary(b => b.Id, b => b.BookingCode)
            : new Dictionary<Guid, string>();

        return new PagedResultDto<OperationalApprovalTicketDto>(
            totalCount,
            items.Select(t => MapToDto(t, t.BookingId.HasValue && bookingCodeMap.TryGetValue(t.BookingId.Value, out var code) ? code : null)).ToList());
    }

    public virtual async Task<OperationalApprovalTicketDto> GetAsync(Guid id)
    {
        var ticket = await _ticketRepository.FindAsync(id);
        if (ticket == null)
        {
            throw new BusinessException("BookingHotel:TicketNotFound");
        }

        await EnsureUserHasAccessToHotelAsync(ticket.HotelId);

        string? bookingCode = null;
        if (ticket.BookingId.HasValue)
        {
            bookingCode = (await _bookingRepository.FindAsync(ticket.BookingId.Value))?.BookingCode;
        }

        return MapToDto(ticket, bookingCode);
    }

    public virtual async Task<OperationalApprovalTicketDto> CreateAsync(CreateApprovalTicketDto input)
    {
        await EnsureUserHasAccessToHotelAsync(input.HotelId);

        var trimmedReason = input.Reason?.Trim() ?? string.Empty;
        if (trimmedReason.Length < 5)
        {
            throw new BusinessException("BookingHotel:ApprovalTicketReasonRequired");
        }

        string? bookingCode = null;
        if (input.BookingId.HasValue)
        {
            var booking = await _bookingRepository.FindAsync(input.BookingId.Value);
            if (booking != null)
            {
                if (booking.HotelId != input.HotelId)
                {
                    throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
                }
                bookingCode = booking.BookingCode;
            }

            if (input.TicketType is ApprovalTicketType.EarlyCheckIn or ApprovalTicketType.EarlyCheckOut or ApprovalTicketType.LateCheckOut)
            {
                var duplicateExists = await _ticketRepository.AnyAsync(t =>
                    t.HotelId == input.HotelId &&
                    t.BookingId == input.BookingId.Value &&
                    t.TicketType == input.TicketType &&
                    (t.Status == ApprovalTicketStatus.Pending || t.Status == ApprovalTicketStatus.Approved));

                if (duplicateExists)
                {
                    throw new BusinessException("BookingHotel:ApprovalTicketAlreadyExistsForBooking");
                }
            }
        }

        var staffId = CurrentUser.Id ?? Guid.NewGuid();
        var staffName = CurrentUser.UserName ?? CurrentUser.Name ?? "Staff";

        var ticket = new OperationalApprovalTicket(
            GuidGenerator.Create(),
            input.HotelId,
            input.TicketType,
            staffId,
            staffName,
            trimmedReason,
            CurrentTenant.Id,
            input.BookingId,
            input.FolioId,
            input.RoomNumber,
            input.Amount,
            input.DiscountPercent);

        await _ticketRepository.InsertAsync(ticket, autoSave: true);

        if (_staffNotificationPublisher != null)
        {
            await _staffNotificationPublisher.PublishAsync(new StaffNotificationPublishRequest
            {
                TargetRole = StaffNotificationTargetRole.HotelManager,
                TenantId = CurrentTenant.Id,
                HotelId = ticket.HotelId,
                ActorUserId = CurrentUser.Id,
                Category = StaffNotificationCategory.Approval,
                EventType = StaffNotificationEventType.ApprovalTicketCreated,
                Severity = StaffNotificationSeverity.Urgent,
                Parameters = new Dictionary<string, string?>
                {
                    ["staffName"] = staffName,
                    ["ticketType"] = ticket.TicketType.ToString(),
                    ["reason"] = trimmedReason
                },
                ActionUrl = "/manager/approvals",
                RelatedEntityId = ticket.Id,
                DeduplicationKey = $"approval-created:{ticket.Id}"
            });
        }

        return MapToDto(ticket, bookingCode);
    }

    [Authorize(BookingHotelPermissions.Bookings.ApproveException)]
    public virtual async Task<OperationalApprovalTicketDto> ApproveAsync(Guid id)
    {
        var ticket = await _ticketRepository.FindAsync(id);
        if (ticket == null)
        {
            throw new BusinessException("BookingHotel:TicketNotFound");
        }

        await EnsureUserHasAccessToHotelAsync(ticket.HotelId);

        var managerId = CurrentUser.Id ?? Guid.NewGuid();
        var managerName = CurrentUser.UserName ?? CurrentUser.Name ?? "Manager";

        // Segregation of Duties (Spec 006 FR-013): Người yêu cầu phải khác người duyệt
        if (CurrentUser.Id.HasValue && ticket.RequestedByStaffId == CurrentUser.Id.Value)
        {
            throw new BusinessException("BookingHotel:CannotApproveOwnRequest");
        }

        ticket.Approve(managerId, managerName, Clock.Now);
        await _ticketRepository.UpdateAsync(ticket, autoSave: true);

        if (_folioSyncService != null &&
            (ticket.TicketType == ApprovalTicketType.FolioLineItemVoid ||
             ticket.TicketType == ApprovalTicketType.FolioAdjustment))
        {
            await _folioSyncService.ApplyApprovedFolioTicketAsync(ticket, CurrentUser.Id);
        }

        if (_noShowProcessingService != null &&
            ticket.TicketType == ApprovalTicketType.NoShowReinstate)
        {
            await _noShowProcessingService.ApplyApprovedReinstateTicketAsync(ticket, managerId, managerName);
        }

        if (_staffNotificationPublisher != null)
        {
            await _staffNotificationPublisher.PublishAsync(new StaffNotificationPublishRequest
            {
                TargetRole = StaffNotificationTargetRole.Receptionist,
                TenantId = ticket.TenantId,
                HotelId = ticket.HotelId,
                TargetUserId = ticket.RequestedByStaffId,
                ActorUserId = CurrentUser.Id,
                Category = StaffNotificationCategory.Approval,
                EventType = StaffNotificationEventType.ApprovalTicketReviewed,
                Severity = StaffNotificationSeverity.Info,
                Parameters = new Dictionary<string, string?>
                {
                    ["ticketType"] = ticket.TicketType.ToString(),
                    ["reviewerName"] = managerName,
                    ["decision"] = "Approved / Đã duyệt",
                    ["note"] = "OK"
                },
                ActionUrl = ticket.FolioId.HasValue ? "/frontdesk/folios" : "/frontdesk/reservations",
                RelatedEntityId = ticket.Id,
                DeduplicationKey = $"approval-approved:{ticket.Id}"
            });
        }

        return MapToDto(ticket);
    }

    [Authorize(BookingHotelPermissions.Bookings.ApproveException)]
    public virtual async Task<OperationalApprovalTicketDto> RejectAsync(Guid id, ReviewApprovalTicketDto input)
    {
        var ticket = await _ticketRepository.FindAsync(id);
        if (ticket == null)
        {
            throw new BusinessException("BookingHotel:TicketNotFound");
        }

        if (string.IsNullOrWhiteSpace(input.RejectionReason))
        {
            throw new BusinessException("BookingHotel:RejectionReasonRequired");
        }

        await EnsureUserHasAccessToHotelAsync(ticket.HotelId);

        var managerId = CurrentUser.Id ?? Guid.NewGuid();
        var managerName = CurrentUser.UserName ?? CurrentUser.Name ?? "Manager";

        // Segregation of Duties (Spec 006 FR-013): Người yêu cầu phải khác người duyệt
        if (CurrentUser.Id.HasValue && ticket.RequestedByStaffId == CurrentUser.Id.Value)
        {
            throw new BusinessException("BookingHotel:CannotApproveOwnRequest");
        }

        ticket.Reject(managerId, managerName, input.RejectionReason, Clock.Now);
        await _ticketRepository.UpdateAsync(ticket, autoSave: true);

        if (_staffNotificationPublisher != null)
        {
            await _staffNotificationPublisher.PublishAsync(new StaffNotificationPublishRequest
            {
                TargetRole = StaffNotificationTargetRole.Receptionist,
                TenantId = ticket.TenantId,
                HotelId = ticket.HotelId,
                TargetUserId = ticket.RequestedByStaffId,
                ActorUserId = CurrentUser.Id,
                Category = StaffNotificationCategory.Approval,
                EventType = StaffNotificationEventType.ApprovalTicketReviewed,
                Severity = StaffNotificationSeverity.Warning,
                Parameters = new Dictionary<string, string?>
                {
                    ["ticketType"] = ticket.TicketType.ToString(),
                    ["reviewerName"] = managerName,
                    ["decision"] = "Rejected / Từ chối",
                    ["note"] = input.RejectionReason.Trim()
                },
                ActionUrl = ticket.FolioId.HasValue ? "/frontdesk/folios" : "/frontdesk/reservations",
                RelatedEntityId = ticket.Id,
                DeduplicationKey = $"approval-rejected:{ticket.Id}"
            });
        }

        return MapToDto(ticket);
    }

    public virtual async Task<OperationalApprovalTicketDto> CancelAsync(Guid id)
    {
        var ticket = await _ticketRepository.FindAsync(id);
        if (ticket == null)
        {
            throw new BusinessException("BookingHotel:TicketNotFound");
        }

        if (CurrentUser.IsAuthenticated &&
            ticket.RequestedByStaffId != CurrentUser.GetId() &&
            !CurrentUser.IsInRole(BookingHotelRoleConsts.SystemAdmin) &&
            !CurrentUser.IsInRole(BookingHotelRoleConsts.TenantAdmin))
        {
            throw new BusinessException("BookingHotel:OnlyCreatorCanCancelTicket");
        }

        ticket.Cancel();
        await _ticketRepository.UpdateAsync(ticket, autoSave: true);

        return MapToDto(ticket);
    }

    private async Task EnsureUserHasAccessToHotelAsync(Guid hotelId)
    {
        var isHotelStaff = CurrentUser.IsInRole(BookingHotelRoleConsts.HotelManager) ||
                           CurrentUser.IsInRole(BookingHotelRoleConsts.Receptionist);

        if (!isHotelStaff)
        {
            return;
        }

        var userId = CurrentUser.GetId();
        var hasAccess = await _assignmentRepository.AnyAsync(a => a.UserId == userId && a.HotelId == hotelId && a.IsActive);

        if (!hasAccess)
        {
            throw new BusinessException("BookingHotel:CrossHotelOperationForbidden");
        }
    }

    private static OperationalApprovalTicketDto MapToDto(OperationalApprovalTicket ticket, string? bookingCode = null)
    {
        return new OperationalApprovalTicketDto
        {
            Id = ticket.Id,
            TenantId = ticket.TenantId,
            HotelId = ticket.HotelId,
            TicketType = ticket.TicketType,
            Status = ticket.Status,
            RequestedByStaffId = ticket.RequestedByStaffId,
            RequestedByStaffName = ticket.RequestedByStaffName,
            BookingId = ticket.BookingId,
            BookingCode = bookingCode,
            FolioId = ticket.FolioId,
            RoomNumber = ticket.RoomNumber,
            Amount = ticket.Amount,
            DiscountPercent = ticket.DiscountPercent,
            Reason = ticket.Reason,
            ReviewedByManagerId = ticket.ReviewedByManagerId,
            ReviewedByManagerName = ticket.ReviewedByManagerName,
            ReviewedAt = ticket.ReviewedAt,
            RejectionReason = ticket.RejectionReason,
            CreationTime = ticket.CreationTime,
            CreatorId = ticket.CreatorId,
            LastModificationTime = ticket.LastModificationTime,
            LastModifierId = ticket.LastModifierId
        };
    }
}
