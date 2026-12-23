using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.Manager.Rooms.Jobs;
using BookingHotel.Notifications;
using BookingHotel.Payments;
using BookingHotel.Permissions;
using BookingHotel.Rooms;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.Domain.Repositories;

namespace BookingHotel.Frontdesk;

[RemoteService(IsEnabled = false)]
[Authorize(BookingHotelPermissions.Rooms.Default)]
public class FrontdeskRoomRackAppService : FrontdeskAppServiceBase, IFrontdeskRoomRackAppService
{
    private readonly IRepository<Room, Guid> _roomRepository;
    private readonly IRepository<RoomType, Guid> _roomTypeRepository;
    private readonly IRepository<RoomAssignment, Guid> _roomAssignmentRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<BookingRoomGuest, Guid> _bookingRoomGuestRepository;
    private readonly IRepository<PaymentTransaction, Guid> _paymentTransactionRepository;
    private readonly FrontdeskStayDomainService _stayDomainService;
    private readonly BookingPaymentDomainService _paymentDomainService;

    public FrontdeskRoomRackAppService(
        IRepository<UserHotelAssignment, Guid> userHotelAssignmentRepository,
        IRepository<Room, Guid> roomRepository,
        IRepository<RoomType, Guid> roomTypeRepository,
        IRepository<RoomAssignment, Guid> roomAssignmentRepository,
        IRepository<Booking, Guid> bookingRepository,
        IRepository<BookingRoomGuest, Guid> bookingRoomGuestRepository,
        IRepository<PaymentTransaction, Guid> paymentTransactionRepository,
        FrontdeskStayDomainService stayDomainService,
        BookingPaymentDomainService paymentDomainService)
        : base(userHotelAssignmentRepository)
    {
        _roomRepository = roomRepository;
        _roomTypeRepository = roomTypeRepository;
        _roomAssignmentRepository = roomAssignmentRepository;
        _bookingRepository = bookingRepository;
        _bookingRoomGuestRepository = bookingRoomGuestRepository;
        _paymentTransactionRepository = paymentTransactionRepository;
        _stayDomainService = stayDomainService;
        _paymentDomainService = paymentDomainService;
    }

    public async Task<FrontdeskRoomRackDto> GetAsync(GetFrontdeskRoomRackInputDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);

        var allRooms = await _roomRepository.GetListAsync(r => r.HotelId == input.HotelId);
        var roomTypes = await _roomTypeRepository.GetListAsync(rt => rt.HotelId == input.HotelId);
        var roomTypeDict = roomTypes.ToDictionary(rt => rt.Id);

        var roomIds = allRooms.Select(r => r.Id).ToList();
        var activeAssignments = roomIds.Count > 0
            ? await _roomAssignmentRepository.GetListAsync(a => roomIds.Contains(a.RoomId) && a.IsActive)
            : new List<RoomAssignment>();

        var bookingIds = activeAssignments.Select(a => a.BookingId).Distinct().ToList();
        var bookings = bookingIds.Count > 0
            ? await _bookingRepository.GetListAsync(b => bookingIds.Contains(b.Id))
            : new List<Booking>();
        var bookingDict = bookings.ToDictionary(b => b.Id);

        var roomGuests = bookingIds.Count > 0
            ? await _bookingRoomGuestRepository.GetListAsync(g => bookingIds.Contains(g.BookingId))
            : new List<BookingRoomGuest>();
        var paymentTransactions = bookingIds.Count > 0
            ? await _paymentTransactionRepository.GetListAsync(p => bookingIds.Contains(p.BookingId))
            : new List<PaymentTransaction>();
        var paymentsByBooking = paymentTransactions
            .GroupBy(p => p.BookingId)
            .ToDictionary(g => g.Key, g => g.ToList());
        var primaryGuestByBooking = roomGuests
            .GroupBy(g => g.BookingId)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.RoomIndex).First());

        var assignmentsByRoom = activeAssignments
            .GroupBy(a => a.RoomId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var mappedAll = allRooms.Select(room =>
        {
            var rackStatus = _stayDomainService.ComputeRoomRackStatus(room);
            roomTypeDict.TryGetValue(room.RoomTypeId, out var rt);
            var roomTypeName = rt?.Name ?? string.Empty;
            var guestCapacity = room.Capacity > 0 ? room.Capacity : (rt?.StandardOccupancy ?? 2);
            var maxOccupancy = rt?.MaxOccupancy ?? guestCapacity;

            FrontdeskRoomBookingSummaryDto? linkedBooking = null;
            if (assignmentsByRoom.TryGetValue(room.Id, out var roomAssignments))
            {
                var linked = roomAssignments
                    .Select(a => bookingDict.TryGetValue(a.BookingId, out var b) ? b : null)
                    .Where(b => b != null && (b.BookingStatus == BookingStatus.CheckedIn || b.BookingStatus == BookingStatus.Confirmed))
                    .OrderByDescending(b => b!.BookingStatus == BookingStatus.CheckedIn)
                    .ThenBy(b => b!.CheckInDate)
                    .FirstOrDefault();

                if (linked != null)
                {
                    primaryGuestByBooking.TryGetValue(linked.Id, out var primaryGuest);
                    var displayGuestName = primaryGuest != null && !string.IsNullOrWhiteSpace(primaryGuest.GuestFullName)
                        ? primaryGuest.GuestFullName.Trim()
                        : linked.GuestFullName;
                    var displayGuestPhone = linked.IsBookingForSomeoneElse && !string.IsNullOrWhiteSpace(primaryGuest?.GuestContactInfo)
                        ? primaryGuest!.GuestContactInfo!
                        : linked.GuestPhone;

                    paymentsByBooking.TryGetValue(linked.Id, out var linkedPayments);
                    var paymentSummary = _paymentDomainService.CalculatePaymentSummary(linked.TotalAmount, linkedPayments);

                    linkedBooking = new FrontdeskRoomBookingSummaryDto
                    {
                        BookingId = linked.Id,
                        BookingCode = linked.BookingCode,
                        GuestFullName = displayGuestName,
                        GuestPhone = displayGuestPhone,
                        CheckInDate = linked.CheckInDate,
                        CheckOutDate = linked.CheckOutDate,
                        BookingStatus = linked.BookingStatus,
                        PaymentStatus = linked.PaymentStatus,
                        TotalAmount = linked.TotalAmount,
                        DepositAmount = linked.DepositAmount,
                        TotalPaidAmount = paymentSummary.TotalPaidAmount,
                        OutstandingAmount = paymentSummary.OutstandingAmount,
                        RoomsCount = Math.Max(1, linked.RoomsCount),
                        GuestCount = guestCapacity,
                        IsIdentityVerified = linked.IsIdentityVerified
                    };
                }
            }

            return new FrontdeskRoomRackItemDto
            {
                RoomId = room.Id,
                RoomNumber = room.RoomNumber,
                Floor = room.Floor,
                Building = room.Building,
                RoomTypeId = room.RoomTypeId,
                RoomTypeName = roomTypeName,
                Capacity = guestCapacity,
                MaxOccupancy = maxOccupancy,
                SizeSquareMeters = rt?.SizeSquareMeters ?? 0,
                BedType = room.BedType,
                Description = room.Description,
                RackStatus = rackStatus,
                OccupancyStatus = room.OccupancyStatus,
                OperationalStatus = room.OperationalStatus,
                IsReadyForCheckIn = rackStatus == FrontdeskRoomRackStatus.Ready || rackStatus == FrontdeskRoomRackStatus.Reserved,
                UnavailableReason = rackStatus == FrontdeskRoomRackStatus.Unavailable
                    ? (room.OutOfServiceReason ?? room.MaintenanceReason)
                    : null,
                CurrentBooking = linkedBooking
            };
        })
        .OrderBy(r => r.Floor)
        .ThenBy(r => r.RoomNumber, StringComparer.OrdinalIgnoreCase)
        .ToList();

        var filtered = mappedAll.AsEnumerable();
        if (input.Floor.HasValue)
        {
            filtered = filtered.Where(r => r.Floor == input.Floor.Value);
        }
        if (input.RoomTypeId.HasValue)
        {
            filtered = filtered.Where(r => r.RoomTypeId == input.RoomTypeId.Value);
        }
        if (input.RackStatus.HasValue)
        {
            filtered = filtered.Where(r => r.RackStatus == input.RackStatus.Value);
        }
        if (!string.IsNullOrWhiteSpace(input.Search))
        {
            var q = input.Search.Trim();
            filtered = filtered.Where(r =>
                r.RoomNumber.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.RoomTypeName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (r.CurrentBooking != null && (
                    r.CurrentBooking.GuestFullName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    r.CurrentBooking.BookingCode.Contains(q, StringComparison.OrdinalIgnoreCase))));
        }

        return new FrontdeskRoomRackDto
        {
            HotelId = input.HotelId,
            TotalRooms = mappedAll.Count,
            ReadyCount = mappedAll.Count(r => r.RackStatus == FrontdeskRoomRackStatus.Ready),
            ReservedCount = mappedAll.Count(r => r.RackStatus == FrontdeskRoomRackStatus.Reserved),
            OccupiedCount = mappedAll.Count(r => r.RackStatus == FrontdeskRoomRackStatus.Occupied),
            NotReadyCount = mappedAll.Count(r => r.RackStatus == FrontdeskRoomRackStatus.NotReady),
            UnavailableCount = mappedAll.Count(r => r.RackStatus == FrontdeskRoomRackStatus.Unavailable),
            Floors = mappedAll.Select(r => r.Floor).Distinct().OrderBy(f => f).ToList(),
            Rooms = filtered.ToList()
        };
    }

    public async Task<FrontdeskEmergencyCloseRoomResultDto> EmergencyCloseRoomAsync(FrontdeskEmergencyCloseRoomInputDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);

        var reason = input.Reason?.Trim() ?? string.Empty;
        var description = input.IncidentDescription?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new UserFriendlyException("Vui lòng nhập lý do sự cố khẩn cấp.");
        }
        if (string.IsNullOrWhiteSpace(description))
        {
            throw new UserFriendlyException("Vui lòng nhập mô tả chi tiết sự cố.");
        }

        var room = await _roomRepository.GetAsync(input.RoomId);
        if (room.HotelId != input.HotelId)
        {
            throw new UserFriendlyException("Phòng không thuộc cơ sở khách sạn hiện tại.");
        }
        if (room.OperationalStatus == RoomOperationalStatus.OutOfService)
        {
            throw new UserFriendlyException($"Phòng {room.RoomNumber} hiện đã ở trạng thái dừng khẩn cấp.");
        }

        var closureRepository = LazyServiceProvider.LazyGetRequiredService<IRepository<RoomClosure, Guid>>();
        var resolutionRepository = LazyServiceProvider.LazyGetRequiredService<IRepository<AffectedBookingResolution, Guid>>();
        var hotelRepository = LazyServiceProvider.LazyGetService<IRepository<Hotel, Guid>>();
        var customerNotificationPublisher = LazyServiceProvider.LazyGetService<ICustomerNotificationPublisher>();
        var staffNotificationPublisher = LazyServiceProvider.LazyGetService<IStaffNotificationPublisher>();
        var backgroundJobManager = LazyServiceProvider.LazyGetService<IBackgroundJobManager>();

        var now = Clock.Now;
        room.OperationalStatus = RoomOperationalStatus.OutOfService;
        room.OutOfServiceReason = reason;
        room.OutOfServiceEndDate = input.EstimatedRecoveryTime;
        await _roomRepository.UpdateAsync(room);

        var closure = new RoomClosure(
            GuidGenerator.Create(),
            input.HotelId,
            room.Id,
            RoomClosureType.Emergency,
            reason,
            now,
            null,
            description,
            input.EstimatedRecoveryTime,
            CurrentTenant.Id
        );
        await closureRepository.InsertAsync(closure);

        var endThreshold = input.EstimatedRecoveryTime ?? now.AddDays(7);
        var affectedAssignments = await _roomAssignmentRepository.GetListAsync(a =>
            a.RoomId == room.Id &&
            a.IsActive &&
            a.FromDate < endThreshold &&
            a.ToDate > now);

        var affectedBookingIds = affectedAssignments.Select(a => a.BookingId).Distinct().ToList();
        var affectedBookings = affectedBookingIds.Count > 0
            ? await _bookingRepository.GetListAsync(b => affectedBookingIds.Contains(b.Id))
            : new List<Booking>();
        var bookingDict = affectedBookings.ToDictionary(b => b.Id);

        var resolutionsByBookingId = new Dictionary<Guid, AffectedBookingResolution>();
        foreach (var assignment in affectedAssignments)
        {
            var resolution = new AffectedBookingResolution(
                GuidGenerator.Create(),
                closure.Id,
                assignment.BookingId,
                CurrentTenant.Id
            );
            await resolutionRepository.InsertAsync(resolution);
            resolutionsByBookingId[assignment.BookingId] = resolution;
        }

        var reassignedImmediately = false;
        string? reassignedToRoomNumber = null;
        string? reassignedBookingCode = null;
        var isCustomerNotified = false;
        Guid? reassignedBookingId = null;

        if (input.AlternativeRoomId.HasValue && affectedAssignments.Count > 0)
        {
            var primaryAssignment = affectedAssignments
                .Select(a => new
                {
                    Assignment = a,
                    Booking = bookingDict.TryGetValue(a.BookingId, out var b) ? b : null
                })
                .Where(x => x.Booking != null && (x.Booking.BookingStatus == BookingStatus.CheckedIn || x.Booking.BookingStatus == BookingStatus.Confirmed))
                .OrderByDescending(x => x.Booking!.BookingStatus == BookingStatus.CheckedIn)
                .ThenBy(x => x.Booking!.CheckInDate)
                .FirstOrDefault();

            if (primaryAssignment?.Booking != null)
            {
                var booking = primaryAssignment.Booking;
                var altRoom = await _roomRepository.GetAsync(input.AlternativeRoomId.Value);
                if (altRoom.HotelId != input.HotelId || altRoom.Id == room.Id)
                {
                    throw new UserFriendlyException("Phòng thay thế không hợp lệ.");
                }
                if (!altRoom.IsActive || altRoom.OperationalStatus != RoomOperationalStatus.Active)
                {
                    throw new UserFriendlyException($"Phòng {altRoom.RoomNumber} hiện không sẵn sàng khai thác.");
                }

                var hasOverlap = await _roomAssignmentRepository.AnyAsync(a =>
                    a.RoomId == altRoom.Id &&
                    a.IsActive &&
                    a.BookingId != booking.Id &&
                    a.FromDate < booking.CheckOutDate &&
                    a.ToDate > booking.CheckInDate);

                if (hasOverlap)
                {
                    throw new UserFriendlyException($"Phòng {altRoom.RoomNumber} đã có lịch đặt trùng trong thời gian lưu trú của khách.");
                }

                // Cập nhật trạng thái phòng cũ & phòng mới
                if (room.OccupancyStatus == RoomOccupancyStatus.Occupied)
                {
                    room.HousekeepingStatus = HousekeepingStatus.Dirty;
                }
                if (room.OccupancyStatus == RoomOccupancyStatus.Occupied || room.OccupancyStatus == RoomOccupancyStatus.Reserved)
                {
                    room.OccupancyStatus = RoomOccupancyStatus.Vacant;
                    await _roomRepository.UpdateAsync(room);
                }

                primaryAssignment.Assignment.RoomId = altRoom.Id;
                primaryAssignment.Assignment.RoomTypeId = altRoom.RoomTypeId;
                await _roomAssignmentRepository.UpdateAsync(primaryAssignment.Assignment);

                if (booking.BookingStatus == BookingStatus.CheckedIn)
                {
                    altRoom.OccupancyStatus = RoomOccupancyStatus.Occupied;
                    await _roomRepository.UpdateAsync(altRoom);
                }
                else if (booking.BookingStatus == BookingStatus.Confirmed && altRoom.OccupancyStatus == RoomOccupancyStatus.Vacant)
                {
                    altRoom.OccupancyStatus = RoomOccupancyStatus.Reserved;
                    await _roomRepository.UpdateAsync(altRoom);
                }

                var oldRoomType = await _roomTypeRepository.FindAsync(room.RoomTypeId);
                var newRoomType = await _roomTypeRepository.FindAsync(altRoom.RoomTypeId);
                var isUpgrade = (newRoomType?.BasePrice ?? 0) > (oldRoomType?.BasePrice ?? 0);

                if (resolutionsByBookingId.TryGetValue(booking.Id, out var primaryResolution))
                {
                    primaryResolution.ResolutionType = isUpgrade
                        ? AffectedBookingResolutionType.RoomUpgrade
                        : AffectedBookingResolutionType.RoomChange;
                    primaryResolution.AlternativeRoomId = altRoom.Id;
                    primaryResolution.Notes = $"Lễ tân chuyển phòng khẩn cấp: {reason}";
                    primaryResolution.ResolvedBy = CurrentUser.Id;
                    primaryResolution.ResolvedTime = now;

                    if (customerNotificationPublisher != null && booking.GuestId.HasValue)
                    {
                        var hotelName = hotelRepository != null
                            ? (await hotelRepository.FindAsync(input.HotelId))?.Name ?? "Booking Hotel"
                            : "Booking Hotel";

                        await customerNotificationPublisher.PublishSafeAsync(new CustomerNotificationPublishRequest
                        {
                            CustomerUserId = booking.GuestId,
                            EventType = CustomerNotificationEventType.RoomReassigned,
                            BookingId = booking.Id,
                            BookingCode = booking.BookingCode,
                            HotelTenantId = booking.TenantId,
                            HotelId = booking.HotelId,
                            DeduplicationKey = CustomerNotificationDomainService.BuildRoomReassignedDedupKey(
                                booking.Id,
                                room.RoomNumber,
                                altRoom.RoomNumber,
                                now),
                            Parameters = new Dictionary<string, string>
                            {
                                ["bookingCode"] = booking.BookingCode,
                                ["hotelName"] = hotelName,
                                ["oldRoomNumber"] = room.RoomNumber,
                                ["newRoomNumber"] = altRoom.RoomNumber
                            }
                        });
                        primaryResolution.IsCustomerNotified = true;
                        isCustomerNotified = true;
                    }

                    await resolutionRepository.UpdateAsync(primaryResolution);
                }

                reassignedImmediately = true;
                reassignedToRoomNumber = altRoom.RoomNumber;
                reassignedBookingCode = booking.BookingCode;
                reassignedBookingId = booking.Id;
            }
        }

        // Gửi email cảnh báo bất đồng bộ cho các booking bị ảnh hưởng chưa được chuyển ngay
        var unresolvedBookingIds = resolutionsByBookingId
            .Where(kv => !kv.Value.ResolvedTime.HasValue)
            .Select(kv => kv.Key)
            .ToList();

        if (backgroundJobManager != null && unresolvedBookingIds.Count > 0)
        {
            await backgroundJobManager.EnqueueAsync(new EmergencyClosureNotificationArgs
            {
                HotelId = input.HotelId,
                RoomClosureId = closure.Id,
                AffectedBookingIds = unresolvedBookingIds,
                Reason = reason,
                IncidentDescription = description
            });
        }

        // Luôn gửi thông báo khẩn cho Quản lý khách sạn biết Lễ tân vừa dừng phòng khẩn cấp
        if (staffNotificationPublisher != null)
        {
            await staffNotificationPublisher.PublishAsync(new StaffNotificationPublishRequest
            {
                TargetRole = StaffNotificationTargetRole.HotelManager,
                TenantId = CurrentTenant.Id,
                HotelId = input.HotelId,
                ActorUserId = CurrentUser.Id,
                Category = StaffNotificationCategory.RoomAndStay,
                EventType = StaffNotificationEventType.RoomClosureBookingImpact,
                Severity = StaffNotificationSeverity.Urgent,
                Parameters = new Dictionary<string, string?>
                {
                    ["roomNumber"] = room.RoomNumber,
                    ["reason"] = reason,
                    ["affectedCount"] = affectedBookingIds.Count.ToString()
                },
                ActionUrl = "/manager/rooms",
                RelatedEntityId = closure.Id
            });
        }

        await PublishHotelRealtimeAsync(
            input.HotelId,
            BookingHotel.Realtime.RealtimeEventType.RoomClosureChanged,
            BookingHotel.Realtime.RealtimeModules.Rooms,
            room.Id,
            "FrontdeskEmergencyClosureCreated");

        if (reassignedBookingId.HasValue)
        {
            await PublishHotelRealtimeAsync(
                input.HotelId,
                BookingHotel.Realtime.RealtimeEventType.BookingRoomChanged,
                BookingHotel.Realtime.RealtimeModules.Bookings,
                reassignedBookingId.Value,
                "FrontdeskEmergencyRoomReassigned");
        }

        return new FrontdeskEmergencyCloseRoomResultDto
        {
            ClosureId = closure.Id,
            RoomId = room.Id,
            RoomNumber = room.RoomNumber,
            AffectedBookingsCount = affectedBookingIds.Count,
            ReassignedImmediately = reassignedImmediately,
            ReassignedToRoomNumber = reassignedToRoomNumber,
            ReassignedBookingCode = reassignedBookingCode,
            IsCustomerNotified = isCustomerNotified
        };
    }

    public async Task<FrontdeskReopenRoomResultDto> ReopenRoomAsync(FrontdeskReopenRoomInputDto input)
    {
        await CheckFrontdeskHotelAccessAsync(input.HotelId);

        var room = await _roomRepository.GetAsync(input.RoomId);
        if (room.HotelId != input.HotelId)
        {
            throw new UserFriendlyException(L["Frontdesk:ReopenRoomWrongHotel"]);
        }
        if (!room.IsActive)
        {
            throw new UserFriendlyException(L["Frontdesk:ReopenRoomDeactivated", room.RoomNumber]);
        }
        if (room.OperationalStatus == RoomOperationalStatus.Active &&
            room.OccupancyStatus != RoomOccupancyStatus.Blocked)
        {
            throw new UserFriendlyException(L["Frontdesk:ReopenRoomAlreadyActive", room.RoomNumber]);
        }

        var now = Clock.Now;
        var note = string.IsNullOrWhiteSpace(input.RecoveryNote) ? null : input.RecoveryNote.Trim();
        var closureRepository = LazyServiceProvider.LazyGetRequiredService<IRepository<RoomClosure, Guid>>();

        var activeClosures = await closureRepository.GetListAsync(c =>
            c.RoomId == room.Id &&
            (c.Status == RoomClosureStatus.Pending || c.Status == RoomClosureStatus.Active));

        foreach (var closure in activeClosures)
        {
            closure.Status = RoomClosureStatus.Resolved;
            closure.EndDate = now;
            closure.RecoveryConfirmedBy = CurrentUser.Id;
            closure.RecoveryConfirmedTime = now;
            if (!string.IsNullOrWhiteSpace(note))
            {
                var actor = CurrentUser.UserName ?? CurrentUser.Email ?? "Frontdesk";
                var suffix = $"[{actor}]: {note}";
                var combined = string.IsNullOrWhiteSpace(closure.IncidentDescription)
                    ? suffix
                    : $"{closure.IncidentDescription}\n{suffix}";
                closure.IncidentDescription = combined.Length > 1000 ? combined[..1000] : combined;
            }
            await closureRepository.UpdateAsync(closure);
        }

        room.OperationalStatus = RoomOperationalStatus.Active;
        room.OutOfServiceReason = null;
        room.OutOfServiceEndDate = null;
        room.MaintenanceReason = null;
        room.MaintenanceEndDate = null;

        if (room.OccupancyStatus == RoomOccupancyStatus.Blocked)
        {
            var activeAssignments = await _roomAssignmentRepository.GetListAsync(a =>
                a.RoomId == room.Id && a.IsActive);
            var bookingIds = activeAssignments.Select(a => a.BookingId).Distinct().ToList();
            var bookings = bookingIds.Count > 0
                ? await _bookingRepository.GetListAsync(b => bookingIds.Contains(b.Id))
                : new List<Booking>();

            if (bookings.Any(b => b.BookingStatus == BookingStatus.CheckedIn))
            {
                room.OccupancyStatus = RoomOccupancyStatus.Occupied;
            }
            else if (bookings.Any(b => b.BookingStatus == BookingStatus.Confirmed))
            {
                room.OccupancyStatus = RoomOccupancyStatus.Reserved;
            }
            else
            {
                room.OccupancyStatus = RoomOccupancyStatus.Vacant;
            }
        }

        if (room.HousekeepingStatus == HousekeepingStatus.Dirty ||
            room.HousekeepingStatus == HousekeepingStatus.Cleaning)
        {
            room.HousekeepingStatus = HousekeepingStatus.Clean;
        }

        await _roomRepository.UpdateAsync(room);

        await PublishHotelRealtimeAsync(
            input.HotelId,
            BookingHotel.Realtime.RealtimeEventType.RoomClosureChanged,
            BookingHotel.Realtime.RealtimeModules.Rooms,
            room.Id,
            "FrontdeskRoomReopened");

        await PublishHotelRealtimeAsync(
            input.HotelId,
            BookingHotel.Realtime.RealtimeEventType.RoomStatusChanged,
            BookingHotel.Realtime.RealtimeModules.Rooms,
            room.Id,
            RoomOperationalStatus.Active.ToString());

        return new FrontdeskReopenRoomResultDto
        {
            RoomId = room.Id,
            RoomNumber = room.RoomNumber,
            ResolvedClosuresCount = activeClosures.Count,
            RackStatus = _stayDomainService.ComputeRoomRackStatus(room)
        };
    }
}
