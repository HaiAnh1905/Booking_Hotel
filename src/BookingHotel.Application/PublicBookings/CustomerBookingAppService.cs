using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Concurrency;
using BookingHotel.Folios;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.Notifications;
using BookingHotel.Payments;
using BookingHotel.Promotions;
using BookingHotel.PublicBookings.Dtos;
using BookingHotel.PublicHotels;
using BookingHotel.PublicHotels.Dtos;
using BookingHotel.Realtime;
using BookingHotel.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Data;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Emailing;
using Volo.Abp.Identity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.TenantManagement;
using Volo.Abp.Uow;
using Volo.Abp.Users;

namespace BookingHotel.PublicBookings;

[RemoteService(IsEnabled = false)]
[Authorize]
public class CustomerBookingAppService : ApplicationService, ICustomerBookingAppService
{
    private readonly IRepository<Tenant, Guid> _tenantRepository;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<HotelImage, Guid> _hotelImageRepository;
    private readonly IRepository<RoomType, Guid> _roomTypeRepository;
    private readonly IRepository<Room, Guid> _roomRepository;
    private readonly IRepository<RoomClosure, Guid> _roomClosureRepository;
    private readonly IRepository<RatePlan, Guid> _ratePlanRepository;
    private readonly IRepository<HotelRatePlan, Guid> _hotelRatePlanRepository;
    private readonly IRepository<RoomPriceOverride, Guid> _priceOverrideRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<BookingRoomGuest, Guid> _bookingRoomGuestRepository;
    private readonly IRepository<PaymentTransaction, Guid> _paymentTransactionRepository;
    private readonly IRepository<BookingStayExtension, Guid> _stayExtensionRepository;
    private readonly IRepository<BookingRoomAddition, Guid> _roomAdditionRepository;
    private readonly IRepository<RoomAssignment, Guid> _roomAssignmentRepository;
    private readonly IRepository<IdentityUser, Guid> _userRepository;
    private readonly PublicHotelDiscoveryDomainService _discoveryDomainService;
    private readonly CustomerBookingDomainService _bookingDomainService;
    private readonly BookingPaymentDomainService _paymentDomainService;
    private readonly IStayInventoryLockProvider _lockProvider;
    private readonly BookingConfirmationEmailBuilder _emailBuilder;
    private readonly IEmailSender _emailSender;
    private readonly ICustomerNotificationPublisher? _notificationPublisher;
    private readonly ICustomerEmailNotificationService? _emailNotificationService;
    private readonly CustomerEmailTemplateBuilder? _emailTemplateBuilder;
    private readonly IRepository<Folio, Guid>? _folioRepository;
    private readonly IRepository<FolioLineItem, Guid>? _folioLineItemRepository;
    private readonly IRepository<Promotion, Guid>? _promotionRepository;
    private readonly PromotionDomainService? _promotionDomainService;
    private readonly IRepository<PlatformPromotion, Guid>? _platformPromotionRepository;
    private readonly IRepository<CustomerClaimedPromotion, Guid>? _claimedPromotionRepository;
    private readonly IRepository<RoomInventoryHold, Guid>? _roomInventoryHoldRepository;
    private readonly IRealtimeEventPublisher? _realtimePublisher;
    private readonly int _pendingPaymentExpirationMinutes;
    private readonly int _holdDurationMinutes;

    public CustomerBookingAppService(
        IRepository<Tenant, Guid> tenantRepository,
        IRepository<Hotel, Guid> hotelRepository,
        IRepository<HotelImage, Guid> hotelImageRepository,
        IRepository<RoomType, Guid> roomTypeRepository,
        IRepository<Room, Guid> roomRepository,
        IRepository<RoomClosure, Guid> roomClosureRepository,
        IRepository<RatePlan, Guid> ratePlanRepository,
        IRepository<HotelRatePlan, Guid> hotelRatePlanRepository,
        IRepository<RoomPriceOverride, Guid> priceOverrideRepository,
        IRepository<Booking, Guid> bookingRepository,
        IRepository<BookingRoomGuest, Guid> bookingRoomGuestRepository,
        IRepository<PaymentTransaction, Guid> paymentTransactionRepository,
        IRepository<BookingStayExtension, Guid> stayExtensionRepository,
        IRepository<BookingRoomAddition, Guid> roomAdditionRepository,
        IRepository<RoomAssignment, Guid> roomAssignmentRepository,
        IRepository<IdentityUser, Guid> userRepository,
        PublicHotelDiscoveryDomainService discoveryDomainService,
        CustomerBookingDomainService bookingDomainService,
        BookingPaymentDomainService paymentDomainService,
        IStayInventoryLockProvider lockProvider,
        BookingConfirmationEmailBuilder emailBuilder,
        IEmailSender emailSender,
        IOptions<VnPayOptions>? vnPayOptions = null,
        ICustomerNotificationPublisher? notificationPublisher = null,
        ICustomerEmailNotificationService? emailNotificationService = null,
        CustomerEmailTemplateBuilder? emailTemplateBuilder = null,
        IRepository<Folio, Guid>? folioRepository = null,
        IRepository<FolioLineItem, Guid>? folioLineItemRepository = null,
        IRepository<Promotion, Guid>? promotionRepository = null,
        PromotionDomainService? promotionDomainService = null,
        IRepository<PlatformPromotion, Guid>? platformPromotionRepository = null,
        IRepository<CustomerClaimedPromotion, Guid>? claimedPromotionRepository = null,
        IRepository<RoomInventoryHold, Guid>? roomInventoryHoldRepository = null,
        IRealtimeEventPublisher? realtimePublisher = null,
        IConfiguration? configuration = null)
    {
        _tenantRepository = tenantRepository;
        _hotelRepository = hotelRepository;
        _hotelImageRepository = hotelImageRepository;
        _roomTypeRepository = roomTypeRepository;
        _roomRepository = roomRepository;
        _roomClosureRepository = roomClosureRepository;
        _ratePlanRepository = ratePlanRepository;
        _hotelRatePlanRepository = hotelRatePlanRepository;
        _priceOverrideRepository = priceOverrideRepository;
        _bookingRepository = bookingRepository;
        _bookingRoomGuestRepository = bookingRoomGuestRepository;
        _paymentTransactionRepository = paymentTransactionRepository;
        _stayExtensionRepository = stayExtensionRepository;
        _roomAdditionRepository = roomAdditionRepository;
        _roomAssignmentRepository = roomAssignmentRepository;
        _userRepository = userRepository;
        _discoveryDomainService = discoveryDomainService;
        _bookingDomainService = bookingDomainService;
        _paymentDomainService = paymentDomainService;
        _lockProvider = lockProvider;
        _emailBuilder = emailBuilder;
        _emailSender = emailSender;
        _notificationPublisher = notificationPublisher;
        _emailNotificationService = emailNotificationService;
        _emailTemplateBuilder = emailTemplateBuilder;
        _folioRepository = folioRepository;
        _folioLineItemRepository = folioLineItemRepository;
        _promotionRepository = promotionRepository;
        _promotionDomainService = promotionDomainService;
        _platformPromotionRepository = platformPromotionRepository;
        _claimedPromotionRepository = claimedPromotionRepository;
        _roomInventoryHoldRepository = roomInventoryHoldRepository;
        _realtimePublisher = realtimePublisher;
        _pendingPaymentExpirationMinutes = Math.Max(1, vnPayOptions?.Value?.PendingPaymentExpirationMinutes ?? 15);
        _holdDurationMinutes = Math.Clamp(
            configuration?.GetValue<int?>("RoomHold:DurationMinutes") ?? RoomInventoryHoldConsts.DefaultHoldDurationMinutes,
            1,
            60);
    }

    private DateTime? ResolvePaymentExpiresAt(Booking booking)
    {
        return booking.BookingStatus == BookingStatus.PendingPayment
            ? booking.CreationTime.AddMinutes(_pendingPaymentExpirationMinutes)
            : null;
    }

    private void EnsureCustomerOnlyForBooking()
    {
        if (!CurrentUser.IsAuthenticated || CurrentUser.TenantId.HasValue)
        {
            throw new BusinessException("BookingHotel:CustomerOnlyBookingAllowed");
        }

        var roles = CurrentUser.Roles ?? Array.Empty<string>();
        var isCustomerOnly = roles.Length > 0 && roles.All(r =>
            string.Equals(r, BookingHotelRoleConsts.Customer, StringComparison.OrdinalIgnoreCase));

        if (!isCustomerOnly)
        {
            throw new BusinessException("BookingHotel:CustomerOnlyBookingAllowed");
        }
    }

    public Task<CustomerBookingCheckoutContextDto> PrepareAsync(PrepareCustomerBookingInput input)
    {
        return PrepareInternalAsync(input, forceNewHold: false);
    }

    public Task<CustomerBookingCheckoutContextDto> ReacquireHoldAsync(PrepareCustomerBookingInput input)
    {
        return PrepareInternalAsync(input, forceNewHold: true);
    }

    public async Task ReleaseHoldAsync(ReleaseRoomHoldInput input)
    {
        EnsureCustomerOnlyForBooking();
        if (_roomInventoryHoldRepository == null || input.HoldId == Guid.Empty)
        {
            return;
        }

        var currentUserId = CurrentUser.GetId();
        Guid? releasedHotelId = null;
        Guid? releasedTenantId = null;
        Guid releasedRoomTypeId = Guid.Empty;
        var releasedRoomsCount = 1;

        RoomInventoryHold? targetHold;
        using (DataFilter.Disable<IMultiTenant>())
        {
            targetHold = await _roomInventoryHoldRepository.FirstOrDefaultAsync(h =>
                h.Id == input.HoldId && h.UserId == currentUserId);
        }

        if (targetHold == null || targetHold.Status != RoomInventoryHoldStatus.Active)
        {
            return;
        }

        using (await _lockProvider.AcquireRoomTypeLockAsync(targetHold.HotelId, targetHold.RoomTypeId))
        {
            using var uow = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
            using (DataFilter.Disable<IMultiTenant>())
            {
                var hold = await _roomInventoryHoldRepository.FirstOrDefaultAsync(h =>
                    h.Id == input.HoldId && h.UserId == currentUserId);
                if (hold != null && hold.Status == RoomInventoryHoldStatus.Active)
                {
                    hold.MarkReleased(input.Reason ?? "CustomerReleased", DateTime.UtcNow);
                    await _roomInventoryHoldRepository.UpdateAsync(hold, autoSave: true);
                    releasedHotelId = hold.HotelId;
                    releasedTenantId = hold.TenantId;
                    releasedRoomTypeId = hold.RoomTypeId;
                    releasedRoomsCount = hold.RoomsCount;
                }
            }

            await uow.CompleteAsync();
        }

        if (releasedHotelId.HasValue)
        {
            await PublishRoomInventoryHoldRealtimeAsync(
                releasedHotelId.Value,
                releasedTenantId,
                releasedRoomTypeId,
                releasedRoomsCount,
                "HoldReleased");
        }
    }

    private async Task<CustomerBookingCheckoutContextDto> PrepareInternalAsync(
        PrepareCustomerBookingInput input,
        bool forceNewHold)
    {
        EnsureCustomerOnlyForBooking();
        var currentUserId = CurrentUser.GetId();
        var totalGuests = Math.Max(1, input.Adults + input.Children);
        var stayWindow = _discoveryDomainService.NormalizeStayWindow(
            input.CheckInDate,
            input.CheckOutDate,
            totalGuests,
            Clock.Now.Date,
            input.Rooms);

        var utcNow = DateTime.UtcNow;
        var realtimeNotifications = new List<(Guid HotelId, Guid? TenantId, Guid RoomTypeId, int RoomsCount, string Action)>();
        CustomerBookingCheckoutContextDto dto;

        using (await _lockProvider.AcquireRoomTypeLockAsync(input.HotelId, input.RoomTypeId))
        {
            using var uow = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
            using (DataFilter.Disable<IMultiTenant>())
            {
                RoomInventoryHold? activeHold = null;
                SelectionEvaluationResult eval;

                if (_roomInventoryHoldRepository != null)
                {
                    var userActiveHolds = await _roomInventoryHoldRepository.GetListAsync(h =>
                        h.UserId == currentUserId &&
                        h.Status == RoomInventoryHoldStatus.Active);

                    var liveHolds = new List<RoomInventoryHold>();
                    foreach (var h in userActiveHolds)
                    {
                        if (h.ExpiresAtUtc <= utcNow)
                        {
                            h.MarkExpired(utcNow);
                            await _roomInventoryHoldRepository.UpdateAsync(h, autoSave: true);
                            realtimeNotifications.Add((h.HotelId, h.TenantId, h.RoomTypeId, h.RoomsCount, "HoldExpired"));
                        }
                        else
                        {
                            liveHolds.Add(h);
                        }
                    }

                    if (input.SkipHoldMutation && !forceNewHold)
                    {
                        // F2: Đồng bộ ngầm ưu đãi — chỉ đọc Hold hiện có, không tạo mới hay gia hạn
                        activeHold = liveHolds.FirstOrDefault(h =>
                            (input.ExistingHoldId.HasValue && h.Id == input.ExistingHoldId.Value) ||
                            h.MatchesSelection(input.HotelId, input.RoomTypeId, stayWindow.CheckInDate, stayWindow.CheckOutDate, stayWindow.Rooms));

                        eval = await EvaluateSelectionAsync(
                            input.HotelId,
                            input.RoomTypeId,
                            input.RatePlanId,
                            stayWindow,
                            excludeHoldId: activeHold?.Id,
                            utcNow: utcNow);
                    }
                    else
                    {
                        var exactHold = !forceNewHold
                            ? liveHolds.FirstOrDefault(h =>
                                h.MatchesSelection(input.HotelId, input.RoomTypeId, stayWindow.CheckInDate, stayWindow.CheckOutDate, stayWindow.Rooms))
                            : null;

                        if (exactHold != null)
                        {
                            // F5 cùng lựa chọn hoặc đổi gói giá -> tái sử dụng Hold hiện tại, giữ nguyên ExpiresAtUtc
                            eval = await EvaluateSelectionAsync(
                                input.HotelId,
                                input.RoomTypeId,
                                input.RatePlanId,
                                stayWindow,
                                excludeHoldId: exactHold.Id,
                                utcNow: utcNow);

                            if (eval.SelectedQuote != null && eval.SelectedQuote.IsAvailableForSelection)
                            {
                                if (exactHold.RatePlanId != eval.SelectedQuote.RatePlanId)
                                {
                                    exactHold.UpdateRatePlan(eval.SelectedQuote.RatePlanId);
                                    await _roomInventoryHoldRepository.UpdateAsync(exactHold, autoSave: true);
                                }

                                activeHold = exactHold;

                                // Q2: A — dọn các hold dư thừa (nếu có)
                                foreach (var stray in liveHolds.Where(h => h.Id != exactHold.Id))
                                {
                                    stray.MarkReleased("ReplacedByNewHold", utcNow);
                                    await _roomInventoryHoldRepository.UpdateAsync(stray, autoSave: true);
                                    realtimeNotifications.Add((stray.HotelId, stray.TenantId, stray.RoomTypeId, stray.RoomsCount, "HoldReleased"));
                                }
                            }
                            else if (!input.PreserveExistingHoldOnFailure)
                            {
                                exactHold.MarkReleased("SelectionNoLongerAvailable", utcNow);
                                await _roomInventoryHoldRepository.UpdateAsync(exactHold, autoSave: true);
                                realtimeNotifications.Add((exactHold.HotelId, exactHold.TenantId, exactHold.RoomTypeId, exactHold.RoomsCount, "HoldReleased"));
                            }
                            else
                            {
                                activeHold = exactHold;
                            }
                        }
                        else
                        {
                            var reusableSameRoomTypeHold = liveHolds.FirstOrDefault(h =>
                                (input.ExistingHoldId.HasValue && h.Id == input.ExistingHoldId.Value) ||
                                (h.HotelId == input.HotelId && h.RoomTypeId == input.RoomTypeId));

                            eval = await EvaluateSelectionAsync(
                                input.HotelId,
                                input.RoomTypeId,
                                input.RatePlanId,
                                stayWindow,
                                excludeHoldId: reusableSameRoomTypeHold?.Id,
                                utcNow: utcNow);

                            if (eval.SelectedQuote != null && eval.SelectedQuote.IsAvailableForSelection)
                            {
                                if (!forceNewHold &&
                                    input.PreserveExistingHoldOnFailure &&
                                    reusableSameRoomTypeHold != null &&
                                    reusableSameRoomTypeHold.HotelId == eval.Hotel.Id &&
                                    reusableSameRoomTypeHold.RoomTypeId == eval.RoomType.Id)
                                {
                                    // FR-007: Đổi ngày trên cùng /booking -> cập nhật Hold cũ, nhả ngay đêm cũ, giữ ExpiresAtUtc
                                    reusableSameRoomTypeHold.UpdateSelection(
                                        stayWindow.CheckInDate,
                                        stayWindow.CheckOutDate,
                                        stayWindow.Rooms,
                                        eval.SelectedQuote.RatePlanId);
                                    await _roomInventoryHoldRepository.UpdateAsync(reusableSameRoomTypeHold, autoSave: true);
                                    activeHold = reusableSameRoomTypeHold;
                                    realtimeNotifications.Add((activeHold.HotelId, activeHold.TenantId, activeHold.RoomTypeId, activeHold.RoomsCount, "HoldUpdated"));

                                    foreach (var other in liveHolds.Where(h => h.Id != reusableSameRoomTypeHold.Id))
                                    {
                                        other.MarkReleased("ReplacedByNewHold", utcNow);
                                        await _roomInventoryHoldRepository.UpdateAsync(other, autoSave: true);
                                        realtimeNotifications.Add((other.HotelId, other.TenantId, other.RoomTypeId, other.RoomsCount, "HoldReleased"));
                                    }
                                }
                                else
                                {
                                    // Q2: A + F4 — nhả toàn bộ Hold cũ (kể cả ở khách sạn khác) và cấp Hold mới 10 phút
                                    foreach (var oldHold in liveHolds)
                                    {
                                        oldHold.MarkReleased("ReplacedByNewHold", utcNow);
                                        await _roomInventoryHoldRepository.UpdateAsync(oldHold, autoSave: true);
                                        realtimeNotifications.Add((oldHold.HotelId, oldHold.TenantId, oldHold.RoomTypeId, oldHold.RoomsCount, "HoldReleased"));
                                    }

                                    var newHold = new RoomInventoryHold(
                                        GuidGenerator.Create(),
                                        eval.Hotel.TenantId,
                                        eval.Hotel.Id,
                                        eval.RoomType.Id,
                                        eval.SelectedQuote.RatePlanId,
                                        currentUserId,
                                        stayWindow.CheckInDate,
                                        stayWindow.CheckOutDate,
                                        stayWindow.Rooms,
                                        utcNow.AddMinutes(_holdDurationMinutes));

                                    await _roomInventoryHoldRepository.InsertAsync(newHold, autoSave: true);
                                    activeHold = newHold;
                                    realtimeNotifications.Add((newHold.HotelId, newHold.TenantId, newHold.RoomTypeId, newHold.RoomsCount, "HoldAcquired"));
                                }
                            }
                            else if (input.PreserveExistingHoldOnFailure && reusableSameRoomTypeHold != null)
                            {
                                // FR-007: Ngày mới hết phòng -> bảo toàn nguyên Hold cũ cho khách
                                activeHold = reusableSameRoomTypeHold;
                            }
                            else
                            {
                                foreach (var oldHold in liveHolds)
                                {
                                    oldHold.MarkReleased("ReplacedByNewHold", utcNow);
                                    await _roomInventoryHoldRepository.UpdateAsync(oldHold, autoSave: true);
                                    realtimeNotifications.Add((oldHold.HotelId, oldHold.TenantId, oldHold.RoomTypeId, oldHold.RoomsCount, "HoldReleased"));
                                }
                            }
                        }
                    }
                }
                else
                {
                    eval = await EvaluateSelectionAsync(
                        input.HotelId,
                        input.RoomTypeId,
                        input.RatePlanId,
                        stayWindow,
                        utcNow: utcNow);
                }

                var prefill = await BuildPrefillBookerAsync();
                var paymentPolicy = eval.SelectedQuote != null
                    ? _bookingDomainService.ResolvePaymentPolicy(eval.SelectedQuote.PaymentPolicy)
                    : BookingPaymentPolicy.PayAtHotel;
                var expectedPayment = eval.SelectedQuote != null
                    ? _bookingDomainService.CalculateExpectedPaymentAmount(eval.SelectedQuote.TotalPayableAmount, paymentPolicy)
                    : 0m;

                var availablePromotions = eval.SelectedQuote != null && eval.SelectedQuote.IsAvailableForSelection
                    ? await GetAvailablePromotionsInternalAsync(
                        eval.Hotel,
                        eval.RoomType.Id,
                        eval.SelectedQuote.RatePlanId,
                        stayWindow.CheckInDate,
                        stayWindow.CheckOutDate,
                        stayWindow.Nights,
                        eval.SelectedQuote.TotalPayableAmount,
                        currentUserId)
                    : new List<CustomerAvailablePromotionDto>();

                var claimedPlatformPromotions = eval.SelectedQuote != null && eval.SelectedQuote.IsAvailableForSelection
                    ? await GetClaimedPlatformPromotionsInternalAsync(
                        stayWindow.CheckInDate,
                        stayWindow.CheckOutDate,
                        stayWindow.Nights,
                        eval.SelectedQuote.TotalPayableAmount,
                        currentUserId)
                    : new List<CustomerClaimedCheckoutPromotionDto>();

                dto = new CustomerBookingCheckoutContextDto
                {
                    IsAvailable = eval.SelectedQuote != null && eval.SelectedQuote.IsAvailableForSelection,
                    UnavailableReason = eval.SelectedQuote?.UnavailableReason ?? PublicRateUnavailableReason.SoldOut,
                    HotelId = eval.Hotel.Id,
                    HotelName = eval.Hotel.Name,
                    HotelCode = eval.Hotel.Code,
                    HotelStarRating = eval.Hotel.StarRating,
                    HotelAddress = eval.Hotel.Address,
                    HotelCity = eval.Hotel.City,
                    HotelPhone = eval.Hotel.Phone,
                    HotelEmail = eval.Hotel.Email,
                    HotelThumbnailUrl = eval.HotelThumbnailUrl,
                    StandardCheckInTime = FormatTimeSpan(eval.Hotel.StandardCheckInTime),
                    StandardCheckOutTime = FormatTimeSpan(eval.Hotel.StandardCheckOutTime),
                    HouseRules = eval.Hotel.GetProperty<string>("HouseRules"),
                    RoomTypeId = eval.RoomType.Id,
                    RoomTypeName = eval.RoomType.Name,
                    SizeSquareMeters = eval.RoomType.SizeSquareMeters,
                    MaxOccupancy = eval.RoomType.MaxOccupancy,
                    AvailableRoomCount = eval.Availability.AvailableRoomCount,
                    CheckInDate = stayWindow.CheckInDate,
                    CheckOutDate = stayWindow.CheckOutDate,
                    Nights = stayWindow.Nights,
                    Adults = input.Adults,
                    Children = input.Children,
                    Guests = totalGuests,
                    Rooms = stayWindow.Rooms,
                    Quote = eval.SelectedQuote != null ? MapQuoteDto(eval.SelectedQuote) : null,
                    PaymentPolicy = paymentPolicy,
                    ExpectedPaymentAmount = expectedPayment,
                    PrefillBooker = prefill,
                    AvailablePromotions = availablePromotions,
                    ClaimedPlatformPromotions = claimedPlatformPromotions,
                    ServerNowUtc = utcNow,
                    ActiveHold = activeHold != null ? MapHoldDto(activeHold, utcNow) : null
                };
            }

            await uow.CompleteAsync();
        }

        foreach (var note in realtimeNotifications)
        {
            await PublishRoomInventoryHoldRealtimeAsync(
                note.HotelId,
                note.TenantId,
                note.RoomTypeId,
                note.RoomsCount,
                note.Action);
        }

        return dto;
    }

    private RoomInventoryHoldDto MapHoldDto(RoomInventoryHold hold, DateTime utcNow)
    {
        var remaining = Math.Max(0, (int)Math.Floor((hold.ExpiresAtUtc - utcNow).TotalSeconds));
        return new RoomInventoryHoldDto
        {
            HoldId = hold.Id,
            HotelId = hold.HotelId,
            RoomTypeId = hold.RoomTypeId,
            RatePlanId = hold.RatePlanId,
            CheckInDate = hold.CheckInDate,
            CheckOutDate = hold.CheckOutDate,
            RoomsCount = hold.RoomsCount,
            ExpiresAtUtc = DateTime.SpecifyKind(hold.ExpiresAtUtc, DateTimeKind.Utc),
            RemainingSeconds = remaining,
            HoldDurationMinutes = _holdDurationMinutes
        };
    }

    private async Task PublishRoomInventoryHoldRealtimeAsync(
        Guid hotelId,
        Guid? tenantId,
        Guid roomTypeId,
        int roomsCount,
        string action)
    {
        if (_realtimePublisher == null || hotelId == Guid.Empty)
        {
            return;
        }

        try
        {
            var groups = new List<string>
            {
                RealtimeGroupNames.Hotel(hotelId),
                RealtimeGroupNames.PublicHotel(hotelId)
            };
            if (tenantId.HasValue)
            {
                groups.Add(RealtimeGroupNames.Tenant(tenantId.Value));
            }

            await _realtimePublisher.PublishAsync(
                groups,
                new RealtimeEventMessage
                {
                    EventType = RealtimeEventType.RoomInventoryHoldChanged,
                    Module = RealtimeModules.Rooms,
                    TenantId = tenantId,
                    HotelId = hotelId,
                    EntityId = roomTypeId,
                    ActorUserId = CurrentUser.Id,
                    Action = action,
                    OccurredAtUtc = DateTime.UtcNow,
                    Metadata = new Dictionary<string, string>
                    {
                        ["roomTypeId"] = roomTypeId.ToString("D"),
                        ["roomsCount"] = Math.Max(1, roomsCount).ToString()
                    }
                });
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "[RM-042] Failed to publish RoomInventoryHoldChanged for Hotel {HotelId}.", hotelId);
        }
    }

    public async Task<CustomerPromotionPreviewDto> PreviewPromotionAsync(PreviewCustomerPromotionInput input)
    {
        EnsureCustomerOnlyForBooking();

        if (_promotionDomainService == null)
        {
            throw new BusinessException("BookingHotel:PromotionNotFound");
        }

        var normalizedHotelCode = (input.PromotionCode ?? string.Empty).Trim().ToUpperInvariant();
        var normalizedPlatformCode = (input.PlatformPromotionCode ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalizedHotelCode) && string.IsNullOrWhiteSpace(normalizedPlatformCode))
        {
            throw new BusinessException("BookingHotel:PromotionNotFound");
        }

        var currentUserId = CurrentUser.GetId();
        var totalGuests = Math.Max(1, input.Adults + input.Children);
        var stayWindow = _discoveryDomainService.NormalizeStayWindow(
            input.CheckInDate,
            input.CheckOutDate,
            totalGuests,
            Clock.Now.Date,
            input.Rooms);

        using (DataFilter.Disable<IMultiTenant>())
        {
            var utcNow = DateTime.UtcNow;
            Guid? ownHoldId = null;
            if (_roomInventoryHoldRepository != null)
            {
                var ownHolds = await _roomInventoryHoldRepository.GetListAsync(h =>
                    h.UserId == currentUserId &&
                    h.HotelId == input.HotelId &&
                    h.RoomTypeId == input.RoomTypeId &&
                    h.Status == RoomInventoryHoldStatus.Active &&
                    h.ExpiresAtUtc > utcNow);
                ownHoldId = ownHolds.FirstOrDefault(h =>
                    h.MatchesSelection(
                        input.HotelId,
                        input.RoomTypeId,
                        stayWindow.CheckInDate,
                        stayWindow.CheckOutDate,
                        stayWindow.Rooms))?.Id;
            }

            var eval = await EvaluateSelectionAsync(
                input.HotelId,
                input.RoomTypeId,
                input.RatePlanId,
                stayWindow,
                excludeHoldId: ownHoldId,
                utcNow: utcNow);

            if (eval.SelectedQuote == null || !eval.SelectedQuote.IsAvailableForSelection)
            {
                throw new BusinessException("BookingHotel:RoomNoLongerAvailable");
            }

            var originalTotalAmount = eval.SelectedQuote.TotalPayableAmount;
            PromotionEvaluationResult? hotelResult = null;
            var hotelDiscountAmount = 0m;

            // Bước 1: Tính giảm giá Khách sạn trên giá phòng gốc (nếu có)
            if (!string.IsNullOrWhiteSpace(normalizedHotelCode))
            {
                if (_promotionRepository == null)
                {
                    throw new BusinessException("BookingHotel:PromotionNotFound");
                }

                var promo = await _promotionRepository.FirstOrDefaultAsync(p =>
                    p.HotelId == eval.Hotel.Id && p.Code == normalizedHotelCode);
                var customerUsedCount = promo != null
                    ? await CountActiveCustomerPromoUsagesAsync(promo.Id, currentUserId)
                    : 0;
                var hotelToday = HotelTimeZoneHelper.GetHotelNow(Clock.Now, eval.Hotel.TimeZoneId).Date;

                hotelResult = _promotionDomainService.EvaluateAndCalculateDiscount(
                    promo,
                    eval.Hotel.Id,
                    eval.RoomType.Id,
                    eval.SelectedQuote.RatePlanId,
                    stayWindow.CheckInDate,
                    stayWindow.CheckOutDate,
                    stayWindow.Nights,
                    originalTotalAmount,
                    hotelToday,
                    customerUsedCount);

                hotelDiscountAmount = hotelResult.DiscountAmount;
            }

            // Bước 2 & 3: Tính giảm giá Nền tảng nối tiếp trên AfterHotel (Q1: B & Q2: Custom)
            var afterHotelAmount = originalTotalAmount - hotelDiscountAmount;
            PlatformPromotionEvaluationResult? platformResult = null;
            var platformDiscountAmount = 0m;

            if (!string.IsNullOrWhiteSpace(normalizedPlatformCode))
            {
                platformResult = await EvaluatePlatformPromotionInternalAsync(
                    normalizedPlatformCode,
                    currentUserId,
                    stayWindow.CheckInDate,
                    stayWindow.CheckOutDate,
                    stayWindow.Nights,
                    originalTotalAmount,
                    hotelDiscountAmount);

                platformDiscountAmount = platformResult.PlatformDiscountAmount;
            }

            // Bước 4: Tổng thanh toán cuối cùng
            var finalTotalAmount = afterHotelAmount - platformDiscountAmount;
            var paymentPolicy = _bookingDomainService.ResolvePaymentPolicy(eval.SelectedQuote.PaymentPolicy);
            var expectedPayment = _bookingDomainService.CalculateExpectedPaymentAmount(
                finalTotalAmount,
                paymentPolicy);

            return new CustomerPromotionPreviewDto
            {
                PromotionId = hotelResult?.Promotion.Id,
                Code = hotelResult?.Promotion.Code ?? string.Empty,
                Name = hotelResult?.Promotion.Name ?? string.Empty,
                DiscountType = hotelResult?.Promotion.DiscountType,
                DiscountValue = hotelResult?.Promotion.DiscountValue ?? 0m,
                MaxDiscountAmount = hotelResult?.Promotion.MaxDiscountAmount,
                OriginalTotalAmount = originalTotalAmount,
                DiscountAmount = hotelDiscountAmount,
                AfterHotelAmount = afterHotelAmount,
                PlatformPromotionId = platformResult?.Promotion.Id,
                PlatformCode = platformResult?.Promotion.Code,
                PlatformName = platformResult?.Promotion.Name,
                PlatformDiscountType = platformResult?.Promotion.DiscountType,
                PlatformDiscountValue = platformResult?.Promotion.DiscountValue ?? 0m,
                PlatformMaxDiscountAmount = platformResult?.Promotion.MaxDiscountAmount,
                PlatformDiscountAmount = platformDiscountAmount,
                TotalDiscountAmount = hotelDiscountAmount + platformDiscountAmount,
                FinalTotalAmount = finalTotalAmount,
                ExpectedPaymentAmount = expectedPayment
            };
        }
    }

    public async Task<CustomerBookingDetailDto> CreateAsync(CreateCustomerBookingInput input)
    {
        EnsureCustomerOnlyForBooking();

        if (!input.AcceptedBookingTerms || !input.AcceptedCancellationAndPaymentPolicy)
        {
            throw new BusinessException("BookingHotel:PolicyAcceptanceRequired");
        }

        var currentUserId = CurrentUser.GetId();
        var totalGuests = Math.Max(1, input.Adults + input.Children);
        var stayWindow = _discoveryDomainService.NormalizeStayWindow(
            input.CheckInDate,
            input.CheckOutDate,
            totalGuests,
            Clock.Now.Date,
            input.Rooms);

        var resolvedGuests = _bookingDomainService.ResolveAndValidateRoomGuests(
            stayWindow.Rooms,
            input.Booker.FullName,
            input.Booker.Country,
            input.Booker.Phone,
            input.IsBookingForSomeoneElse,
            input.RoomGuests.Select(g => new RoomGuestDeclaration
            {
                RoomIndex = g.RoomIndex,
                GuestFullName = g.GuestFullName,
                GuestNationality = g.GuestNationality,
                GuestContactInfo = g.GuestContactInfo,
                IsSameAsBooker = g.IsSameAsBooker
            }).ToList());

        var formattedSpecialRequests = _bookingDomainService.FormatSpecialRequestsSummary(
            input.SpecialRequests == null
                ? null
                : new SpecialRequestOptions
                {
                    ExtraBed = input.SpecialRequests.ExtraBed,
                    NonSmokingRoom = input.SpecialRequests.NonSmokingRoom,
                    EarlyCheckIn = input.SpecialRequests.EarlyCheckIn,
                    EstimatedArrivalTime = input.SpecialRequests.EstimatedArrivalTime,
                    Notes = input.SpecialRequests.Notes
                });

        if (string.IsNullOrWhiteSpace(input.IdempotencyKey))
        {
            throw new BusinessException("BookingHotel:IdempotencyKeyRequired");
        }

        if (!input.ExpectedTotalAmount.HasValue || input.ExpectedTotalAmount.Value <= 0m)
        {
            throw new BusinessException("BookingHotel:ExpectedTotalAmountRequired");
        }

        var normalizedIdempotencyKey = input.IdempotencyKey.Trim();

        CustomerBookingDetailDto createdDetail;
        var wasAlreadyCreated = false;
        Guid? convertedHotelTenantId = null;
        var convertedHoldRoomsCount = stayWindow.Rooms;

        using (await _lockProvider.AcquireRoomTypeLockAsync(input.HotelId, input.RoomTypeId))
        {
            using var uow = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
            using (DataFilter.Disable<IMultiTenant>())
            {
                // 0. Idempotency check (F4: luôn kiểm tra trước bước kiểm tra Hold hết hạn)
                if (normalizedIdempotencyKey != null)
                {
                    var existing = await _bookingRepository.FirstOrDefaultAsync(b =>
                        b.GuestId == currentUserId &&
                        b.IdempotencyKey == normalizedIdempotencyKey);
                    if (existing != null)
                    {
                        wasAlreadyCreated = true;
                        createdDetail = await BuildBookingDetailDtoAsync(existing);
                        await uow.CompleteAsync();
                        return createdDetail;
                    }
                }

                // 0.5. RM-042: Xác thực phiên giữ phòng tạm thời (nếu client gửi HoldId) hoặc tự tìm Hold khớp của user
                var utcNow = DateTime.UtcNow;
                RoomInventoryHold? holdToConvert = null;
                if (_roomInventoryHoldRepository != null)
                {
                    if (input.HoldId.HasValue)
                    {
                        var hold = await _roomInventoryHoldRepository.FirstOrDefaultAsync(h =>
                            h.Id == input.HoldId.Value &&
                            h.UserId == currentUserId);

                        if (hold == null ||
                            !hold.IsCurrentlyActive(utcNow) ||
                            !hold.MatchesSelection(
                                input.HotelId,
                                input.RoomTypeId,
                                stayWindow.CheckInDate,
                                stayWindow.CheckOutDate,
                                stayWindow.Rooms))
                        {
                            throw new BusinessException("BookingHotel:RoomHoldExpired");
                        }

                        holdToConvert = hold;
                    }
                    else
                    {
                        var matchingHolds = await _roomInventoryHoldRepository.GetListAsync(h =>
                            h.UserId == currentUserId &&
                            h.HotelId == input.HotelId &&
                            h.RoomTypeId == input.RoomTypeId &&
                            h.Status == RoomInventoryHoldStatus.Active &&
                            h.ExpiresAtUtc > utcNow);
                        holdToConvert = matchingHolds.FirstOrDefault(h =>
                            h.MatchesSelection(
                                input.HotelId,
                                input.RoomTypeId,
                                stayWindow.CheckInDate,
                                stayWindow.CheckOutDate,
                                stayWindow.Rooms));
                    }
                }

                // 1 & 2. Authoritative live availability, rate plan & pricing re-verification
                var eval = await EvaluateSelectionAsync(
                    input.HotelId,
                    input.RoomTypeId,
                    input.RatePlanId,
                    stayWindow,
                    excludeHoldId: holdToConvert?.Id,
                    utcNow: utcNow);

                if (eval.SelectedQuote == null || !eval.SelectedQuote.IsAvailableForSelection)
                {
                    var reason = eval.SelectedQuote?.UnavailableReason ?? PublicRateUnavailableReason.SoldOut;
                    if (reason == PublicRateUnavailableReason.ClosedToArrival ||
                        reason == PublicRateUnavailableReason.ClosedToDeparture ||
                        reason == PublicRateUnavailableReason.ClosedToArrivalAndDeparture)
                    {
                        throw new BusinessException("BookingHotel:RatePlanUnavailable");
                    }

                    throw new BusinessException("BookingHotel:RoomNoLongerAvailable");
                }

                var quote = eval.SelectedQuote;
                var originalTotalAmount = quote.TotalPayableAmount;
                var discountAmount = 0m;
                var platformDiscountAmount = 0m;
                var finalTotalAmount = originalTotalAmount;
                Promotion? appliedPromotion = null;
                PlatformPromotion? appliedPlatformPromotion = null;

                // Bước 1: Áp dụng mã Khuyến mãi Khách sạn trên giá phòng gốc (nếu có)
                if (!string.IsNullOrWhiteSpace(input.PromotionCode))
                {
                    if (_promotionRepository == null || _promotionDomainService == null)
                    {
                        throw new BusinessException("BookingHotel:PromotionNotFound");
                    }

                    var normalizedPromoCode = input.PromotionCode.Trim().ToUpperInvariant();
                    var promo = await _promotionRepository.FirstOrDefaultAsync(p =>
                        p.HotelId == eval.Hotel.Id && p.Code == normalizedPromoCode);
                    var customerUsedCount = promo != null
                        ? await CountActiveCustomerPromoUsagesAsync(promo.Id, currentUserId)
                        : 0;
                    var hotelToday = HotelTimeZoneHelper.GetHotelNow(Clock.Now, eval.Hotel.TimeZoneId).Date;

                    var promoResult = _promotionDomainService.EvaluateAndCalculateDiscount(
                        promo,
                        eval.Hotel.Id,
                        eval.RoomType.Id,
                        quote.RatePlanId,
                        stayWindow.CheckInDate,
                        stayWindow.CheckOutDate,
                        stayWindow.Nights,
                        originalTotalAmount,
                        hotelToday,
                        customerUsedCount);

                    appliedPromotion = promoResult.Promotion;
                    discountAmount = promoResult.DiscountAmount;
                    finalTotalAmount = promoResult.FinalTotalAmount;
                }

                // Bước 2–4: Áp dụng mã Ưu đãi Nền tảng nối tiếp trên phần còn lại (RM-041: Q1 B & Q2 Custom)
                if (!string.IsNullOrWhiteSpace(input.PlatformPromotionCode))
                {
                    var normalizedPlatformCode = input.PlatformPromotionCode.Trim().ToUpperInvariant();
                    var platformEval = await EvaluatePlatformPromotionInternalAsync(
                        normalizedPlatformCode,
                        currentUserId,
                        stayWindow.CheckInDate,
                        stayWindow.CheckOutDate,
                        stayWindow.Nights,
                        originalTotalAmount,
                        discountAmount);

                    appliedPlatformPromotion = platformEval.Promotion;
                    platformDiscountAmount = platformEval.PlatformDiscountAmount;
                    finalTotalAmount = platformEval.FinalTotalAmount;
                }

                if (Math.Abs(input.ExpectedTotalAmount.Value - finalTotalAmount) >= 1m)
                {
                    throw new BusinessException("BookingHotel:PriceChangedDuringCheckout")
                        .WithData("UpdatedTotalAmount", finalTotalAmount);
                }

                // 3. Payment policy & initial booking status
                var paymentPolicy = _bookingDomainService.ResolvePaymentPolicy(quote.PaymentPolicy);
                var initialStatus = _bookingDomainService.DetermineInitialBookingStatus(paymentPolicy);
                var expectedPaymentAmount = _bookingDomainService.CalculateExpectedPaymentAmount(
                    finalTotalAmount,
                    paymentPolicy);
                var depositAmount = paymentPolicy == BookingPaymentPolicy.PayDeposit ? expectedPaymentAmount : 0m;

                // 4. Generate unique BookingCode & PricingSnapshotJson
                var bookingCode = await GenerateUniqueBookingCodeAsync();
                var snapshot = new BookingPricingSnapshot
                {
                    HotelName = eval.Hotel.Name,
                    HotelCity = eval.Hotel.City,
                    HotelAddress = eval.Hotel.Address,
                    HotelPhone = eval.Hotel.Phone,
                    HotelEmail = eval.Hotel.Email,
                    HotelStarRating = eval.Hotel.StarRating,
                    HotelThumbnailUrl = eval.HotelThumbnailUrl,
                    StandardCheckInTime = FormatTimeSpan(eval.Hotel.StandardCheckInTime),
                    StandardCheckOutTime = FormatTimeSpan(eval.Hotel.StandardCheckOutTime),
                    HouseRules = eval.Hotel.GetProperty<string>("HouseRules"),
                    RoomTypeName = eval.RoomType.Name,
                    IsRefundable = quote.IsRefundable,
                    CancellationCutoffHours = quote.CancellationCutoffHours,
                    IncludesBreakfast = quote.IncludesBreakfast,
                    DailyPrices = quote.DailyPrices.Select(d => new PublicDailyPriceDto
                    {
                        Date = d.Date,
                        Price = d.Price
                    }).ToList()
                };

                var bookingId = GuidGenerator.Create();
                var booking = new Booking(
                    bookingId,
                    eval.Hotel.Id,
                    bookingCode,
                    input.Booker.FullName.Trim(),
                    input.Booker.Phone.Trim(),
                    input.Booker.Email.Trim(),
                    stayWindow.CheckInDate,
                    stayWindow.CheckOutDate,
                    finalTotalAmount,
                    depositAmount,
                    initialStatus,
                    PaymentStatus.Unpaid,
                    RoomAssignmentStatus.Unassigned,
                    isDirectBooking: false,
                    guestIdentityNumberMasked: null,
                    specialRequests: formattedSpecialRequests,
                    guestId: currentUserId,
                    tenantId: eval.Hotel.TenantId,
                    roomTypeId: eval.RoomType.Id)
                {
                    RatePlanId = quote.RatePlanId,
                    RatePlanCode = quote.RatePlanCode,
                    RatePlanName = quote.RatePlanName,
                    RoomsCount = stayWindow.Rooms,
                    AdultsCount = input.Adults,
                    ChildrenCount = input.Children,
                    BookerCountry = string.IsNullOrWhiteSpace(input.Booker.Country) ? null : input.Booker.Country.Trim(),
                    IsBookingForSomeoneElse = input.IsBookingForSomeoneElse,
                    PaymentPolicy = paymentPolicy,
                    ExpectedPaymentAmount = expectedPaymentAmount,
                    PromotionId = appliedPromotion?.Id,
                    PromotionCode = appliedPromotion?.Code,
                    OriginalTotalAmount = originalTotalAmount,
                    DiscountAmount = discountAmount,
                    PlatformPromotionId = appliedPlatformPromotion?.Id,
                    PlatformPromotionCode = appliedPlatformPromotion?.Code,
                    PlatformDiscountAmount = platformDiscountAmount,
                    IdempotencyKey = normalizedIdempotencyKey,
                    PricingSnapshotJson = JsonSerializer.Serialize(snapshot)
                };

                await _bookingRepository.InsertAsync(booking, autoSave: false);

                if (holdToConvert != null && _roomInventoryHoldRepository != null)
                {
                    holdToConvert.MarkConverted(bookingId, utcNow);
                    await _roomInventoryHoldRepository.UpdateAsync(holdToConvert, autoSave: false);
                    convertedHoldRoomsCount = holdToConvert.RoomsCount;
                }

                convertedHotelTenantId = eval.Hotel.TenantId;

                if (appliedPromotion != null && _promotionRepository != null)
                {
                    appliedPromotion.IncrementUsedCount(1);
                    await _promotionRepository.UpdateAsync(appliedPromotion, autoSave: false);
                }

                if (appliedPlatformPromotion != null && _platformPromotionRepository != null)
                {
                    using (CurrentTenant.Change(null))
                    {
                        appliedPlatformPromotion.IncrementUsedCount(1);
                        await _platformPromotionRepository.UpdateAsync(appliedPlatformPromotion, autoSave: false);
                    }
                }

                var guestEntities = new List<BookingRoomGuest>(resolvedGuests.Count);
                foreach (var rg in resolvedGuests)
                {
                    var guestEntity = new BookingRoomGuest(
                        GuidGenerator.Create(),
                        bookingId,
                        rg.RoomIndex,
                        rg.GuestFullName,
                        rg.IsSameAsBooker,
                        rg.GuestNationality,
                        rg.GuestContactInfo,
                        eval.Hotel.TenantId);
                    guestEntities.Add(guestEntity);
                    await _bookingRoomGuestRepository.InsertAsync(guestEntity, autoSave: false);
                }

                await uow.SaveChangesAsync();
                await uow.CompleteAsync();

                createdDetail = BuildBookingDetailFromSnapshot(booking, snapshot, guestEntities);
                createdDetail.TotalPaidAmount = 0m;
                createdDetail.OutstandingAmount = booking.TotalAmount;
            }
        }

        if (!wasAlreadyCreated)
        {
            await PublishRoomInventoryHoldRealtimeAsync(
                input.HotelId,
                convertedHotelTenantId,
                input.RoomTypeId,
                convertedHoldRoomsCount,
                "HoldConverted");
        }

        // Non-blocking rich confirmation email via RM-023 Outbox (deduplicated with RM-022 booking-created key)
        if (!wasAlreadyCreated && !string.IsNullOrWhiteSpace(createdDetail.BookerEmail))
        {
            var bookingDetailUrl = _emailTemplateBuilder?.BuildBookingDetailUrl(createdDetail.Id);
            var (subject, htmlBody) = _emailBuilder.Build(createdDetail, bookingDetailUrl);
            var createdEventType = createdDetail.BookingStatus == BookingStatus.PendingPayment
                ? CustomerNotificationEventType.BookingPendingPaymentCreated
                : CustomerNotificationEventType.BookingConfirmedCreated;

            if (_emailNotificationService != null)
            {
                await _emailNotificationService.EnqueuePrebuiltSafeAsync(new CustomerEmailPrebuiltRequest
                {
                    CustomerUserId = CurrentUser.GetId(),
                    RecipientEmail = createdDetail.BookerEmail,
                    BookingId = createdDetail.Id,
                    BookingCode = createdDetail.BookingCode,
                    HotelId = createdDetail.HotelId,
                    EventType = createdEventType,
                    Language = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
                    Subject = subject,
                    HtmlBody = htmlBody,
                    DeduplicationKey = CustomerNotificationDomainService.BuildBookingCreatedDedupKey(createdDetail.Id)
                });
            }
            else
            {
                try
                {
                    await _emailSender.SendAsync(createdDetail.BookerEmail, subject, htmlBody, isBodyHtml: true);
                }
                catch (Exception ex)
                {
                    Logger.LogWarning(
                        ex,
                        "Failed to send booking confirmation email for BookingCode={BookingCode} to {Email}. Booking remains persisted.",
                        createdDetail.BookingCode,
                        createdDetail.BookerEmail);
                }
            }
        }

        // Non-blocking customer in-app notification (#101 Confirmed / #102 PendingPayment)
        if (!wasAlreadyCreated && _notificationPublisher != null)
        {
            var isPendingPayment = createdDetail.BookingStatus == BookingStatus.PendingPayment;
            var eventType = isPendingPayment
                ? CustomerNotificationEventType.BookingPendingPaymentCreated
                : CustomerNotificationEventType.BookingConfirmedCreated;
            var expStr = createdDetail.PaymentExpiresAt.HasValue
                ? createdDetail.PaymentExpiresAt.Value.ToString("HH:mm dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture)
                : "-";
            await _notificationPublisher.PublishSafeAsync(new CustomerNotificationPublishRequest
            {
                CustomerUserId = CurrentUser.GetId(),
                EventType = eventType,
                BookingId = createdDetail.Id,
                BookingCode = createdDetail.BookingCode,
                HotelId = createdDetail.HotelId,
                DeduplicationKey = CustomerNotificationDomainService.BuildBookingCreatedDedupKey(createdDetail.Id),
                Parameters = new Dictionary<string, string>
                {
                    ["bookingCode"] = createdDetail.BookingCode,
                    ["guestName"] = createdDetail.BookerFullName,
                    ["roomsCount"] = createdDetail.RoomsCount.ToString(),
                    ["hotelName"] = createdDetail.HotelName,
                    ["roomTypeName"] = createdDetail.RoomTypeName,
                    ["checkInDate"] = createdDetail.CheckInDate.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture),
                    ["checkOutDate"] = createdDetail.CheckOutDate.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture),
                    ["amount"] = CustomerNotificationDomainService.FormatVnd(createdDetail.ExpectedPaymentAmount > 0 ? createdDetail.ExpectedPaymentAmount : createdDetail.TotalAmount),
                    ["paymentExpiresAt"] = expStr
                }
            });
        }

        return createdDetail;
    }

    public async Task<PagedResultDto<CustomerBookingSummaryDto>> GetMyBookingsAsync(GetMyBookingsInput input)
    {
        var currentUserId = CurrentUser.GetId();
        var maxCount = Math.Clamp(input.MaxResultCount <= 0 ? 10 : input.MaxResultCount, 1, 50);
        var skipCount = Math.Max(0, input.SkipCount);

        using (DataFilter.Disable<IMultiTenant>())
        {
            var query = await _bookingRepository.GetQueryableAsync();
            query = query.Where(b => b.GuestId == currentUserId);

            if (input.BookingStatus.HasValue)
            {
                query = query.Where(b => b.BookingStatus == input.BookingStatus.Value);
            }

            var totalCount = await AsyncExecuter.CountAsync(query);
            var paged = await AsyncExecuter.ToListAsync(
                query.OrderByDescending(b => b.CreationTime)
                    .Skip(skipCount)
                    .Take(maxCount));

            if (paged.Count == 0)
            {
                return new PagedResultDto<CustomerBookingSummaryDto>(totalCount, new List<CustomerBookingSummaryDto>());
            }

            var hotelIds = paged.Select(b => b.HotelId).Distinct().ToList();
            var roomTypeIds = paged.Where(b => b.RoomTypeId.HasValue).Select(b => b.RoomTypeId!.Value).Distinct().ToList();

            var hotels = (await _hotelRepository.GetListAsync(h => hotelIds.Contains(h.Id)))
                .ToDictionary(h => h.Id);
            var roomTypes = roomTypeIds.Count > 0
                ? (await _roomTypeRepository.GetListAsync(rt => roomTypeIds.Contains(rt.Id))).ToDictionary(rt => rt.Id)
                : new Dictionary<Guid, RoomType>();
            var hotelThumbs = (await _hotelImageRepository.GetListAsync(img => hotelIds.Contains(img.HotelId)))
                .GroupBy(img => img.HotelId)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).First().Url);

            var pagedBookingIds = paged.Select(b => b.Id).ToList();
            var parentIds = paged.Where(b => b.ParentBookingId.HasValue).Select(b => b.ParentBookingId!.Value).Distinct().ToList();
            var parentBookingCodes = parentIds.Count > 0
                ? (await _bookingRepository.GetListAsync(b => parentIds.Contains(b.Id))).ToDictionary(b => b.Id, b => b.BookingCode)
                : new Dictionary<Guid, string>();
            var paymentTransactions = pagedBookingIds.Count > 0
                ? await _paymentTransactionRepository.GetListAsync(p => pagedBookingIds.Contains(p.BookingId))
                : new List<PaymentTransaction>();
            var paymentsByBooking = paymentTransactions
                .GroupBy(p => p.BookingId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var items = paged.Select(b =>
            {
                var snap = TryDeserializeSnapshot(b.PricingSnapshotJson);
                hotels.TryGetValue(b.HotelId, out var hotel);
                RoomType? rt = null;
                if (b.RoomTypeId.HasValue)
                {
                    roomTypes.TryGetValue(b.RoomTypeId.Value, out rt);
                }

                paymentsByBooking.TryGetValue(b.Id, out var bPayments);
                var paymentSummary = _paymentDomainService.CalculatePaymentSummary(b.TotalAmount, bPayments);
                var hotelNow = HotelTimeZoneHelper.GetHotelNow(Clock.Now, hotel?.TimeZoneId);
                var isRefundable = snap?.IsRefundable ?? false;
                var cutoffHours = snap?.CancellationCutoffHours ?? 0;
                var stdCheckIn = hotel?.StandardCheckInTime ?? new TimeSpan(14, 0, 0);
                var cancelEval = CustomerBookingDomainService.EvaluateCancellationRefund(
                    b,
                    isRefundable,
                    cutoffHours,
                    stdCheckIn,
                    hotelNow,
                    paymentSummary.TotalPaidAmount);

                return new CustomerBookingSummaryDto
                {
                    Id = b.Id,
                    BookingCode = b.BookingCode,
                    HotelId = b.HotelId,
                    HotelName = snap?.HotelName ?? hotel?.Name ?? string.Empty,
                    HotelCity = snap?.HotelCity ?? hotel?.City ?? string.Empty,
                    HotelStarRating = snap?.HotelStarRating ?? hotel?.StarRating ?? 0,
                    HotelThumbnailUrl = snap?.HotelThumbnailUrl ?? hotelThumbs.GetValueOrDefault(b.HotelId),
                    RoomTypeName = snap?.RoomTypeName ?? rt?.Name ?? string.Empty,
                    RatePlanName = b.RatePlanName,
                    RatePlanCode = b.RatePlanCode,
                    CheckInDate = b.CheckInDate,
                    CheckOutDate = b.CheckOutDate,
                    Nights = Math.Max(1, (b.CheckOutDate.Date - b.CheckInDate.Date).Days),
                    RoomsCount = Math.Max(1, b.RoomsCount),
                    AdultsCount = Math.Max(1, b.AdultsCount),
                    ChildrenCount = Math.Max(0, b.ChildrenCount),
                    TotalAmount = b.TotalAmount,
                    PromotionCode = b.PromotionCode,
                    OriginalTotalAmount = b.OriginalTotalAmount > 0m ? b.OriginalTotalAmount : b.TotalAmount,
                    DiscountAmount = b.DiscountAmount,
                    PlatformPromotionCode = b.PlatformPromotionCode,
                    PlatformDiscountAmount = b.PlatformDiscountAmount,
                    ExpectedPaymentAmount = b.ExpectedPaymentAmount > 0 ? b.ExpectedPaymentAmount : b.TotalAmount,
                    TotalPaidAmount = paymentSummary.TotalPaidAmount,
                    OutstandingAmount = paymentSummary.OutstandingAmount,
                    PaymentPolicy = b.PaymentPolicy,
                    PaymentStatus = b.PaymentStatus,
                    BookingStatus = b.BookingStatus,
                    ParentBookingId = b.ParentBookingId,
                    ParentBookingCode = b.ParentBookingId.HasValue
                        ? parentBookingCodes.GetValueOrDefault(b.ParentBookingId.Value)
                        : null,
                    CanCancel = _bookingDomainService.CanCustomerCancel(b, hotelNow.Date),
                    CancellationReason = b.CancellationReason,
                    IsRefundable = isRefundable,
                    CancellationCutoffHours = cutoffHours,
                    CancellationPolicyOutcome = cancelEval.PolicyOutcome,
                    EstimatedCancellationRefundAmount = cancelEval.RefundDueAmount,
                    CancellationRefundDueAmount = b.CancellationRefundDueAmount,
                    CancellationRefundStatus = b.CancellationRefundStatus,
                    IsEarlyCheckIn = b.IsEarlyCheckIn,
                    EarlyCheckInFee = b.EarlyCheckInFee,
                    IsEarlyCheckOut = b.IsEarlyCheckOut,
                    EarlyCheckOutPenaltyAmount = b.EarlyCheckOutPenaltyAmount,
                    EarlyCheckOutRefundDueAmount = b.EarlyCheckOutRefundDueAmount,
                    EarlyCheckOutRefundStatus = b.EarlyCheckOutRefundStatus,
                    IsLateCheckOut = b.IsLateCheckOut,
                    ApprovedLateCheckOutTime = b.ApprovedLateCheckOutTime.HasValue
                        ? CheckOutPolicyDomainService.FormatHm(b.ApprovedLateCheckOutTime.Value)
                        : null,
                    LateCheckOutFee = b.LateCheckOutFee,
                    CreationTime = b.CreationTime,
                    PaymentExpiresAt = ResolvePaymentExpiresAt(b)
                };
            }).ToList();

            return new PagedResultDto<CustomerBookingSummaryDto>(totalCount, items);
        }
    }

    public async Task<CustomerBookingDetailDto> GetDetailAsync(Guid id)
    {
        var currentUserId = CurrentUser.GetId();

        using (DataFilter.Disable<IMultiTenant>())
        {
            var booking = await _bookingRepository.FirstOrDefaultAsync(b => b.Id == id && b.GuestId == currentUserId);
            if (booking == null)
            {
                throw new EntityNotFoundException(typeof(Booking), id);
            }

            return await BuildBookingDetailDtoAsync(booking);
        }
    }

    public async Task<CustomerBookingDetailDto> CancelAsync(Guid id, CancelCustomerBookingInput input)
    {
        var currentUserId = CurrentUser.GetId();

        using (DataFilter.Disable<IMultiTenant>())
        {
            var initialBooking = await _bookingRepository.FirstOrDefaultAsync(b => b.Id == id && b.GuestId == currentUserId);
            if (initialBooking == null)
            {
                throw new EntityNotFoundException(typeof(Booking), id);
            }

            using (await _lockProvider.AcquireRoomTypeAndBookingLockAsync(
                initialBooking.HotelId,
                initialBooking.RoomTypeId ?? Guid.Empty,
                initialBooking.Id))
            using (var uow = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
            {
                var booking = await _bookingRepository.FirstOrDefaultAsync(b => b.Id == id && b.GuestId == currentUserId);
                if (booking == null)
                {
                    throw new EntityNotFoundException(typeof(Booking), id);
                }

                var hotel = await _hotelRepository.FirstOrDefaultAsync(h => h.Id == booking.HotelId);
                var hotelNow = HotelTimeZoneHelper.GetHotelNow(Clock.Now, hotel?.TimeZoneId);
                var hotelToday = hotelNow.Date;

                var normalizedReason = _bookingDomainService.ValidateCustomerCancel(booking, hotelToday, input?.Reason);

                var allPayments = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == booking.Id);
                var paymentSummary = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, allPayments);

                var snap = TryDeserializeSnapshot(booking.PricingSnapshotJson);
                var isRefundable = snap?.IsRefundable ?? false;
                var cutoffHours = snap?.CancellationCutoffHours ?? 0;
                // A7 (Spec 009 FR-009): Đơn đã đặt luôn giữ nguyên snapshot điều kiện hoàn/hủy tại thời điểm đặt;
                // chỉ fallback về RatePlan hiện tại đối với đơn cũ không có PricingSnapshotJson.
                if (snap == null && booking.RatePlanId.HasValue)
                {
                    var rp = await _ratePlanRepository.FirstOrDefaultAsync(r => r.Id == booking.RatePlanId.Value);
                    if (rp != null)
                    {
                        isRefundable = rp.IsRefundable;
                        cutoffHours = rp.CancellationCutoffHours;
                    }
                }

                var stdCheckIn = hotel?.StandardCheckInTime ?? new TimeSpan(14, 0, 0);
                var cancelEval = CustomerBookingDomainService.EvaluateCancellationRefund(
                    booking,
                    isRefundable,
                    cutoffHours,
                    stdCheckIn,
                    hotelNow,
                    paymentSummary.TotalPaidAmount);

                var previousStatus = booking.BookingStatus;
                booking.BookingStatus = BookingStatus.Cancelled;
                booking.CancellationReason = normalizedReason;
                booking.CancellationRefundDueAmount = cancelEval.RefundDueAmount;
                booking.CancellationRefundStatus = cancelEval.RefundDueAmount > 0m
                    ? BookingRefundStatus.PendingRefund
                    : BookingRefundStatus.None;
                booking.RoomAssignmentStatus = RoomAssignmentStatus.Unassigned;
                await _bookingRepository.UpdateAsync(booking);

                // Q2 (RM-039): Hoàn 1 lượt dùng khuyến mãi Khách sạn khi hủy đơn
                if (previousStatus != BookingStatus.Cancelled &&
                    previousStatus != BookingStatus.Rejected &&
                    booking.PromotionId.HasValue &&
                    _promotionRepository != null)
                {
                    var usedPromo = await _promotionRepository.FindAsync(booking.PromotionId.Value);
                    if (usedPromo != null)
                    {
                        usedPromo.DecrementUsedCount(1);
                        await _promotionRepository.UpdateAsync(usedPromo);
                    }
                }

                // RM-041 (F1): Hoàn 1 lượt dùng Ưu đãi Nền tảng (Host DB) khi hủy đơn
                if (previousStatus != BookingStatus.Cancelled &&
                    previousStatus != BookingStatus.Rejected &&
                    booking.PlatformPromotionId.HasValue &&
                    _platformPromotionRepository != null)
                {
                    using (CurrentTenant.Change(null))
                    {
                        var usedPlatformPromo = await _platformPromotionRepository.FindAsync(booking.PlatformPromotionId.Value);
                        if (usedPlatformPromo != null)
                        {
                            usedPlatformPromo.DecrementUsedCount(1);
                            await _platformPromotionRepository.UpdateAsync(usedPlatformPromo);
                        }
                    }
                }

                // Giải phóng toàn bộ phòng vật lý đã gán (nếu có) và cập nhật lại OccupancyStatus tức thời cho Room Rack & Timeline
                var activeAssignments = await _roomAssignmentRepository.GetListAsync(a =>
                    a.BookingId == booking.Id && a.IsActive);
                var affectedRoomIds = activeAssignments.Select(a => a.RoomId).Distinct().ToList();
                foreach (var assign in activeAssignments)
                {
                    assign.IsActive = false;
                    await _roomAssignmentRepository.UpdateAsync(assign);
                }

                if (affectedRoomIds.Count > 0)
                {
                    var affectedRooms = await _roomRepository.GetListAsync(r => affectedRoomIds.Contains(r.Id));
                    var otherAssignments = await _roomAssignmentRepository.GetListAsync(a =>
                        affectedRoomIds.Contains(a.RoomId) && a.IsActive && a.BookingId != booking.Id);
                    var otherBookingIds = otherAssignments.Select(a => a.BookingId).Distinct().ToList();
                    var otherBookings = otherBookingIds.Count > 0
                        ? (await _bookingRepository.GetListAsync(b => otherBookingIds.Contains(b.Id))).ToDictionary(b => b.Id)
                        : new Dictionary<Guid, Booking>();

                    foreach (var room in affectedRooms)
                    {
                        if (room.OccupancyStatus == RoomOccupancyStatus.Blocked)
                        {
                            continue;
                        }

                        var roomOtherAssigns = otherAssignments.Where(a => a.RoomId == room.Id).ToList();
                        var hasCheckedIn = roomOtherAssigns.Any(a =>
                            otherBookings.TryGetValue(a.BookingId, out var ob) && ob.BookingStatus == BookingStatus.CheckedIn);
                        var hasReserved = roomOtherAssigns.Any(a =>
                            otherBookings.TryGetValue(a.BookingId, out var ob) &&
                            (ob.BookingStatus == BookingStatus.Confirmed ||
                             ob.BookingStatus == BookingStatus.PendingConfirmation ||
                             ob.BookingStatus == BookingStatus.PendingPayment) &&
                            a.ToDate > hotelToday);

                        room.OccupancyStatus = hasCheckedIn
                            ? RoomOccupancyStatus.Occupied
                            : hasReserved
                                ? RoomOccupancyStatus.Reserved
                                : RoomOccupancyStatus.Vacant;
                        await _roomRepository.UpdateAsync(room);
                    }
                }

                // Hủy các giao dịch thanh toán trực tuyến đang Pending để ngăn webhook/tab cũ kích hoạt lại đơn đã hủy
                var pendingTxs = await _paymentTransactionRepository.GetListAsync(p =>
                    p.BookingId == booking.Id && p.Status == PaymentTransactionStatus.Pending);
                foreach (var tx in pendingTxs)
                {
                    tx.Status = PaymentTransactionStatus.Cancelled;
                    await _paymentTransactionRepository.UpdateAsync(tx);
                }

                await uow.SaveChangesAsync();
                await uow.CompleteAsync();
            }

            var refreshed = await _bookingRepository.GetAsync(id);
            var cancelledDetail = await BuildBookingDetailDtoAsync(refreshed);

            if (_notificationPublisher != null && refreshed.GuestId.HasValue)
            {
                await _notificationPublisher.PublishSafeAsync(new CustomerNotificationPublishRequest
                {
                    CustomerUserId = refreshed.GuestId,
                    EventType = CustomerNotificationEventType.BookingCancelledByCustomer,
                    BookingId = refreshed.Id,
                    BookingCode = refreshed.BookingCode,
                    HotelTenantId = refreshed.TenantId,
                    HotelId = refreshed.HotelId,
                    DeduplicationKey = CustomerNotificationDomainService.BuildBookingStatusDedupKey(
                        CustomerNotificationEventType.BookingCancelledByCustomer, refreshed.Id),
                    Parameters = new Dictionary<string, string>
                    {
                        ["bookingCode"] = refreshed.BookingCode,
                        ["hotelName"] = cancelledDetail.HotelName
                    }
                });

                if (refreshed.CancellationRefundStatus == BookingRefundStatus.PendingRefund &&
                    refreshed.CancellationRefundDueAmount > 0)
                {
                    await _notificationPublisher.PublishSafeAsync(new CustomerNotificationPublishRequest
                    {
                        CustomerUserId = refreshed.GuestId,
                        EventType = CustomerNotificationEventType.RefundPendingRecorded,
                        BookingId = refreshed.Id,
                        BookingCode = refreshed.BookingCode,
                        HotelTenantId = refreshed.TenantId,
                        HotelId = refreshed.HotelId,
                        DeduplicationKey = CustomerNotificationDomainService.BuildRefundDedupKey(
                            CustomerNotificationEventType.RefundPendingRecorded, refreshed.Id, refreshed.CancellationRefundDueAmount),
                        Parameters = new Dictionary<string, string>
                        {
                            ["bookingCode"] = refreshed.BookingCode,
                            ["hotelName"] = cancelledDetail.HotelName,
                            ["refundAmount"] = CustomerNotificationDomainService.FormatVnd(refreshed.CancellationRefundDueAmount)
                        }
                    });
                }
            }

            return cancelledDetail;
        }
    }

    private async Task<SelectionEvaluationResult> EvaluateSelectionAsync(
        Guid hotelId,
        Guid roomTypeId,
        Guid? ratePlanId,
        NormalizedStayWindow stayWindow,
        Guid? excludeHoldId = null,
        DateTime? utcNow = null)
    {
        var hotel = await _hotelRepository.FirstOrDefaultAsync(h => h.Id == hotelId);
        if (hotel == null || hotel.Status != HotelStatus.Operating)
        {
            throw new EntityNotFoundException(typeof(Hotel), hotelId);
        }

        if (hotel.TenantId.HasValue)
        {
            var tenantExists = await _tenantRepository.AnyAsync(t => t.Id == hotel.TenantId.Value);
            if (!tenantExists)
            {
                throw new EntityNotFoundException(typeof(Hotel), hotelId);
            }
        }

        var roomType = await _roomTypeRepository.FirstOrDefaultAsync(rt => rt.Id == roomTypeId && rt.HotelId == hotel.Id);
        if (roomType == null)
        {
            throw new EntityNotFoundException(typeof(RoomType), roomTypeId);
        }

        var rooms = await _roomRepository.GetListAsync(r => r.HotelId == hotel.Id && r.RoomTypeId == roomType.Id);
        var closures = await _roomClosureRepository.GetListAsync(c =>
            c.HotelId == hotel.Id &&
            (c.Status == RoomClosureStatus.Pending || c.Status == RoomClosureStatus.Active) &&
            c.StartDate < stayWindow.CheckOutDate &&
            (!c.EndDate.HasValue || c.EndDate.Value > stayWindow.CheckInDate));

        var activeBookings = await _bookingRepository.GetListAsync(b =>
            b.HotelId == hotel.Id &&
            BookingStatusExtensions.InventoryOccupyingStatuses.Contains(b.BookingStatus) &&
            b.CheckInDate < stayWindow.CheckOutDate &&
            b.CheckOutDate > stayWindow.CheckInDate);

        var activeBookingIds = activeBookings.Select(b => b.Id).ToList();
        var activeAssignments = activeBookingIds.Count > 0
            ? await _roomAssignmentRepository.GetListAsync(a =>
                a.IsActive &&
                activeBookingIds.Contains(a.BookingId) &&
                a.FromDate < stayWindow.CheckOutDate &&
                a.ToDate > stayWindow.CheckInDate)
            : new List<RoomAssignment>();

        var effectiveUtcNow = utcNow ?? DateTime.UtcNow;
        var activeHolds = _roomInventoryHoldRepository != null
            ? await _roomInventoryHoldRepository.GetListAsync(h =>
                h.HotelId == hotel.Id &&
                h.RoomTypeId == roomType.Id &&
                h.Status == RoomInventoryHoldStatus.Active &&
                h.ExpiresAtUtc > effectiveUtcNow &&
                h.CheckInDate < stayWindow.CheckOutDate &&
                h.CheckOutDate > stayWindow.CheckInDate)
            : new List<RoomInventoryHold>();

        var availability = _discoveryDomainService.CalculateAvailableRoomCount(
            roomType,
            stayWindow,
            rooms,
            closures,
            activeBookings,
            activeAssignments,
            activeHolds,
            excludeHoldId,
            effectiveUtcNow);

        var masterRatePlans = await _ratePlanRepository.GetListAsync(rp => rp.TenantId == hotel.TenantId);
        var hotelRatePlans = await _hotelRatePlanRepository.GetListAsync(hp =>
            hp.HotelId == hotel.Id && hp.RoomTypeId == roomType.Id);
        var priceOverrides = await _priceOverrideRepository.GetListAsync(o =>
            o.HotelId == hotel.Id &&
            o.RoomTypeId == roomType.Id &&
            o.StartDate <= stayWindow.CheckOutDate &&
            o.EndDate >= stayWindow.CheckInDate);

        var quotes = _discoveryDomainService.BuildRatePlanQuotes(
            hotel.TenantId,
            roomType,
            availability,
            stayWindow,
            masterRatePlans,
            hotelRatePlans,
            priceOverrides);

        var selectedQuote = ratePlanId.HasValue
            ? quotes.FirstOrDefault(q => q.RatePlanId == ratePlanId.Value)
            : quotes.FirstOrDefault(q => q.IsStandardBaseRate);

        var hotelImages = await _hotelImageRepository.GetListAsync(img => img.HotelId == hotel.Id);
        var thumb = hotelImages
            .OrderByDescending(i => i.IsPrimary)
            .ThenBy(i => i.SortOrder)
            .ThenBy(i => i.CreationTime)
            .FirstOrDefault()?.Url;

        return new SelectionEvaluationResult
        {
            Hotel = hotel,
            HotelThumbnailUrl = thumb,
            RoomType = roomType,
            Availability = availability,
            SelectedQuote = selectedQuote
        };
    }

    private async Task<PrefillBookerDto> BuildPrefillBookerAsync()
    {
        var userId = CurrentUser.GetId();
        var user = await _userRepository.FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null)
        {
            return new PrefillBookerDto
            {
                FullName = CurrentUser.Name ?? CurrentUser.UserName ?? string.Empty,
                Email = CurrentUser.Email ?? string.Empty,
                Phone = CurrentUser.PhoneNumber ?? string.Empty
            };
        }

        var fullName = $"{user.Surname} {user.Name}".Trim();
        if (string.IsNullOrWhiteSpace(fullName))
        {
            fullName = user.UserName ?? string.Empty;
        }

        return new PrefillBookerDto
        {
            FullName = fullName,
            Email = user.Email ?? string.Empty,
            Phone = user.PhoneNumber ?? string.Empty
        };
    }

    private async Task<string> GenerateUniqueBookingCodeAsync()
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var code = _bookingDomainService.GenerateBookingCode(Clock.Now);
            var exists = await _bookingRepository.AnyAsync(b => b.BookingCode == code);
            if (!exists)
            {
                return code;
            }
        }

        return $"BH-{Clock.Now:yyyyMMdd}-{Guid.NewGuid().ToString("N").Substring(0, 8).ToUpperInvariant()}";
    }

    private async Task<CustomerBookingDetailDto> BuildBookingDetailDtoAsync(Booking booking)
    {
        var guests = (await _bookingRoomGuestRepository.GetListAsync(g => g.BookingId == booking.Id))
            .OrderBy(g => g.RoomIndex)
            .ToList();

        var snap = TryDeserializeSnapshot(booking.PricingSnapshotJson);
        if (snap == null)
        {
            var hotel = await _hotelRepository.FirstOrDefaultAsync(h => h.Id == booking.HotelId);
            var rt = booking.RoomTypeId.HasValue
                ? await _roomTypeRepository.FirstOrDefaultAsync(x => x.Id == booking.RoomTypeId.Value)
                : null;
            var thumb = (await _hotelImageRepository.GetListAsync(i => i.HotelId == booking.HotelId))
                .OrderByDescending(i => i.IsPrimary)
                .ThenBy(i => i.SortOrder)
                .FirstOrDefault()?.Url;

            snap = new BookingPricingSnapshot
            {
                HotelName = hotel?.Name ?? string.Empty,
                HotelCity = hotel?.City ?? string.Empty,
                HotelAddress = hotel?.Address ?? string.Empty,
                HotelPhone = hotel?.Phone ?? string.Empty,
                HotelEmail = hotel?.Email ?? string.Empty,
                HotelStarRating = hotel?.StarRating ?? 0,
                HotelThumbnailUrl = thumb,
                StandardCheckInTime = hotel != null ? FormatTimeSpan(hotel.StandardCheckInTime) : "14:00",
                StandardCheckOutTime = hotel != null ? FormatTimeSpan(hotel.StandardCheckOutTime) : "12:00",
                HouseRules = hotel?.GetProperty<string>("HouseRules"),
                RoomTypeName = rt?.Name ?? string.Empty
            };
        }

        var hotelForTz = await _hotelRepository.FirstOrDefaultAsync(h => h.Id == booking.HotelId);
        var hotelNow = HotelTimeZoneHelper.GetHotelNow(Clock.Now, hotelForTz?.TimeZoneId);
        var hotelToday = hotelNow.Date;

        var detail = BuildBookingDetailFromSnapshot(booking, snap, guests);
        detail.CanCancel = _bookingDomainService.CanCustomerCancel(booking, hotelToday);
        detail.CancellationReason = booking.CancellationReason;
        var paymentTransactions = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == booking.Id);
        var paymentSummary = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, paymentTransactions);
        detail.TotalPaidAmount = paymentSummary.TotalPaidAmount;
        detail.OutstandingAmount = paymentSummary.OutstandingAmount;

        var stdCheckIn = hotelForTz?.StandardCheckInTime ?? new TimeSpan(14, 0, 0);
        var cancelEval = CustomerBookingDomainService.EvaluateCancellationRefund(
            booking,
            detail.IsRefundable,
            detail.CancellationCutoffHours,
            stdCheckIn,
            hotelNow,
            paymentSummary.TotalPaidAmount);
        detail.CancellationPolicyOutcome = cancelEval.PolicyOutcome;
        detail.EstimatedCancellationRefundAmount = cancelEval.RefundDueAmount;
        detail.CancellationRefundDueAmount = booking.CancellationRefundDueAmount;
        detail.CancellationRefundStatus = booking.CancellationRefundStatus;
        detail.CancellationRefundedAt = booking.CancellationRefundedAt;
        detail.CancellationRefundMethod = booking.CancellationRefundMethod;
        detail.PaymentTransactions = paymentTransactions
            .OrderByDescending(p => p.CreationTime)
            .Select(BookingPaymentAppService.MapToDto)
            .ToList();

        var extensions = await _stayExtensionRepository.GetListAsync(e => e.BookingId == booking.Id);
        detail.StayExtensions = extensions
            .OrderByDescending(e => e.CreationTime)
            .Select(e => new CustomerBookingStayExtensionDto
            {
                Id = e.Id,
                PreviousCheckOutDate = e.PreviousCheckOutDate,
                NewCheckOutDate = e.NewCheckOutDate,
                AddedNights = e.AddedNights,
                RatePlanNameSnapshot = e.RatePlanNameSnapshot,
                AdditionalAmount = e.AdditionalAmount,
                NewTotalAmount = e.NewTotalAmount,
                CreationTime = e.CreationTime
            })
            .ToList();

        detail.ParentBookingId = booking.ParentBookingId;
        if (booking.ParentBookingId.HasValue)
        {
            detail.ParentBookingCode = (await _bookingRepository.FirstOrDefaultAsync(b => b.Id == booking.ParentBookingId.Value))?.BookingCode;
        }

        var rootId = booking.ParentBookingId ?? booking.Id;
        var groupBookings = await _bookingRepository.GetListAsync(b =>
            b.HotelId == booking.HotelId && (b.Id == rootId || b.ParentBookingId == rootId));
        var otherGroupBookings = groupBookings.Where(b => b.Id != booking.Id).OrderBy(b => b.CreationTime).ToList();
        if (otherGroupBookings.Count > 0)
        {
            var otherIds = otherGroupBookings.Select(b => b.Id).ToList();
            var otherRtIds = otherGroupBookings.Where(b => b.RoomTypeId.HasValue).Select(b => b.RoomTypeId!.Value).Distinct().ToList();
            var otherRts = otherRtIds.Count > 0
                ? (await _roomTypeRepository.GetListAsync(rt => otherRtIds.Contains(rt.Id))).ToDictionary(rt => rt.Id)
                : new Dictionary<Guid, RoomType>();
            var otherPays = await _paymentTransactionRepository.GetListAsync(p => otherIds.Contains(p.BookingId));
            var otherPaysByBooking = otherPays.GroupBy(p => p.BookingId).ToDictionary(g => g.Key, g => g.ToList());

            detail.LinkedBookings = otherGroupBookings.Select(b =>
            {
                var rtName = b.RoomTypeId.HasValue && otherRts.TryGetValue(b.RoomTypeId.Value, out var rt) ? rt.Name : string.Empty;
                otherPaysByBooking.TryGetValue(b.Id, out var bPays);
                var pSum = _paymentDomainService.CalculatePaymentSummary(b.TotalAmount, bPays);
                return new CustomerLinkedBookingSummaryDto
                {
                    BookingId = b.Id,
                    BookingCode = b.BookingCode,
                    IsParent = b.Id == rootId,
                    RoomTypeName = rtName,
                    RoomsCount = Math.Max(1, b.RoomsCount),
                    CheckInDate = b.CheckInDate,
                    CheckOutDate = b.CheckOutDate,
                    BookingStatus = b.BookingStatus,
                    PaymentStatus = b.PaymentStatus,
                    TotalAmount = b.TotalAmount,
                    OutstandingAmount = pSum.OutstandingAmount
                };
            }).ToList();
        }

        // Sanitized room additions (strictly omitting internal Notes and ProcessedByUserName)
        var roomAdditions = await _roomAdditionRepository.GetListAsync(a =>
            a.ParentBookingId == booking.Id || a.LinkedBookingId == booking.Id);
        detail.RoomAdditions = roomAdditions
            .OrderByDescending(a => a.CreationTime)
            .Select(a => new CustomerBookingRoomAdditionDto
            {
                Id = a.Id,
                LinkedBookingId = a.LinkedBookingId,
                LinkedBookingCode = a.LinkedBookingCode,
                Mode = a.Mode,
                RoomTypeNameSnapshot = a.RoomTypeNameSnapshot,
                RatePlanNameSnapshot = a.RatePlanNameSnapshot,
                CheckInDate = a.CheckInDate,
                CheckOutDate = a.CheckOutDate,
                Nights = a.Nights,
                AddedRoomsCount = a.AddedRoomsCount,
                AssignedRoomNumbersSnapshot = a.AssignedRoomNumbersSnapshot,
                AdditionalAmount = a.AdditionalAmount,
                CreationTime = a.CreationTime
            })
            .ToList();

        // Sanitized service charges from Folio (non-voided ServiceCharge only, zero internal notes)
        if (_folioRepository != null && _folioLineItemRepository != null)
        {
            var folio = await _folioRepository.FirstOrDefaultAsync(f => f.BookingId == booking.Id);
            if (folio != null)
            {
                var serviceItems = await _folioLineItemRepository.GetListAsync(li =>
                    li.FolioId == folio.Id &&
                    li.ItemType == FolioLineItemType.ServiceCharge &&
                    !li.IsVoided);
                detail.ServiceCharges = serviceItems
                    .OrderBy(li => li.ServiceDate)
                    .ThenBy(li => li.CreationTime)
                    .Select(li => new CustomerBookingServiceChargeDto
                    {
                        DescriptionVi = li.DescriptionVi,
                        DescriptionEn = li.DescriptionEn,
                        Category = li.ExtraServiceCategory,
                        Quantity = li.Quantity,
                        UnitPrice = li.UnitPrice,
                        Amount = li.Amount,
                        ServiceDate = li.ServiceDate
                    })
                    .ToList();
            }
        }

        return detail;
    }

    private CustomerBookingDetailDto BuildBookingDetailFromSnapshot(
        Booking booking,
        BookingPricingSnapshot snap,
        IReadOnlyList<BookingRoomGuest> guests)
    {
        return new CustomerBookingDetailDto
        {
            Id = booking.Id,
            BookingCode = booking.BookingCode,
            HotelId = booking.HotelId,
            HotelName = snap.HotelName,
            HotelCity = snap.HotelCity,
            HotelAddress = snap.HotelAddress,
            HotelPhone = snap.HotelPhone,
            HotelEmail = snap.HotelEmail,
            HotelStarRating = snap.HotelStarRating,
            HotelThumbnailUrl = snap.HotelThumbnailUrl,
            StandardCheckInTime = snap.StandardCheckInTime,
            StandardCheckOutTime = snap.StandardCheckOutTime,
            ActualCheckInTime = booking.ActualCheckInTime,
            ActualCheckOutTime = booking.ActualCheckOutTime,
            IsEarlyCheckIn = booking.IsEarlyCheckIn,
            EarlyCheckInFee = booking.EarlyCheckInFee,
            EarlyCheckInWaived = booking.EarlyCheckInWaived,
            IsEarlyCheckOut = booking.IsEarlyCheckOut,
            OriginalCheckOutDate = booking.OriginalCheckOutDate,
            EarlyCheckOutReleasedNights = booking.EarlyCheckOutReleasedNights,
            EarlyCheckOutPenaltyAmount = booking.EarlyCheckOutPenaltyAmount,
            EarlyCheckOutPenaltyWaived = booking.EarlyCheckOutPenaltyWaived,
            EarlyCheckOutRefundDueAmount = booking.EarlyCheckOutRefundDueAmount,
            EarlyCheckOutRefundStatus = booking.EarlyCheckOutRefundStatus,
            IsLateCheckOut = booking.IsLateCheckOut,
            ApprovedLateCheckOutTime = booking.ApprovedLateCheckOutTime.HasValue
                ? CheckOutPolicyDomainService.FormatHm(booking.ApprovedLateCheckOutTime.Value)
                : null,
            LateCheckOutFee = booking.LateCheckOutFee,
            LateCheckOutWaived = booking.LateCheckOutWaived,
            HouseRules = snap.HouseRules,
            RoomTypeName = snap.RoomTypeName,
            RatePlanName = booking.RatePlanName,
            RatePlanCode = booking.RatePlanCode,
            IsRefundable = snap.IsRefundable,
            CancellationCutoffHours = snap.CancellationCutoffHours,
            IncludesBreakfast = snap.IncludesBreakfast,
            CheckInDate = booking.CheckInDate,
            CheckOutDate = booking.CheckOutDate,
            Nights = Math.Max(1, (booking.CheckOutDate.Date - booking.CheckInDate.Date).Days),
            RoomsCount = Math.Max(1, booking.RoomsCount),
            AdultsCount = Math.Max(1, booking.AdultsCount),
            ChildrenCount = Math.Max(0, booking.ChildrenCount),
            TotalAmount = booking.TotalAmount,
            PromotionCode = booking.PromotionCode,
            OriginalTotalAmount = booking.OriginalTotalAmount > 0m ? booking.OriginalTotalAmount : booking.TotalAmount,
            DiscountAmount = booking.DiscountAmount,
            PlatformPromotionCode = booking.PlatformPromotionCode,
            PlatformDiscountAmount = booking.PlatformDiscountAmount,
            ExpectedPaymentAmount = booking.ExpectedPaymentAmount > 0 ? booking.ExpectedPaymentAmount : booking.TotalAmount,
            PaymentPolicy = booking.PaymentPolicy,
            PaymentStatus = booking.PaymentStatus,
            BookingStatus = booking.BookingStatus,
            BookerFullName = booking.GuestFullName,
            BookerEmail = booking.GuestEmail,
            BookerPhone = booking.GuestPhone,
            BookerCountry = booking.BookerCountry,
            IsBookingForSomeoneElse = booking.IsBookingForSomeoneElse,
            SpecialRequests = booking.SpecialRequests,
            RoomGuests = guests.OrderBy(g => g.RoomIndex).Select(g => new BookingRoomGuestDto
            {
                RoomIndex = g.RoomIndex,
                GuestFullName = g.GuestFullName,
                GuestNationality = g.GuestNationality,
                GuestContactInfo = g.GuestContactInfo,
                IsSameAsBooker = g.IsSameAsBooker
            }).ToList(),
            DailyPrices = snap.DailyPrices ?? new List<PublicDailyPriceDto>(),
            CreationTime = booking.CreationTime,
            PaymentExpiresAt = ResolvePaymentExpiresAt(booking)
        };
    }

    private static BookingPricingSnapshot? TryDeserializeSnapshot(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<BookingPricingSnapshot>(json);
        }
        catch
        {
            return null;
        }
    }

    private static PublicRatePlanQuoteDto MapQuoteDto(PublicRatePlanQuoteResult q)
    {
        return new PublicRatePlanQuoteDto
        {
            RatePlanId = q.RatePlanId,
            RatePlanName = q.RatePlanName,
            RatePlanCode = q.RatePlanCode,
            Description = q.Description,
            IsStandardBaseRate = q.IsStandardBaseRate,
            IsRefundable = q.IsRefundable,
            IncludesBreakfast = q.IncludesBreakfast,
            BreakfastGuestCount = q.BreakfastGuestCount,
            CancellationCutoffHours = q.CancellationCutoffHours,
            PaymentPolicy = q.PaymentPolicy,
            AverageNightlyPrice = q.AverageNightlyPrice,
            MinNightlyPrice = q.MinNightlyPrice,
            MaxNightlyPrice = q.MaxNightlyPrice,
            HasVaryingNightlyPrices = q.HasVaryingNightlyPrices,
            DailyPrices = q.DailyPrices.Select(dp => new PublicDailyPriceDto
            {
                Date = dp.Date,
                Price = dp.Price
            }).ToList(),
            PerRoomStayPrice = q.PerRoomStayPrice,
            TotalStayPrice = q.TotalStayPrice,
            IsTaxAndFeeIncluded = q.IsTaxAndFeeIncluded,
            TaxAndFeeAmount = q.TaxAndFeeAmount,
            TotalPayableAmount = q.TotalPayableAmount,
            Nights = q.Nights,
            RoomsCount = q.RoomsCount,
            IsBlockedByCta = q.IsBlockedByCta,
            IsBlockedByCtd = q.IsBlockedByCtd,
            IsAvailableForSelection = q.IsAvailableForSelection,
            UnavailableReason = q.UnavailableReason
        };
    }

    private static string FormatTimeSpan(TimeSpan time) => $"{time.Hours:00}:{time.Minutes:00}";

    private async Task<int> CountActiveCustomerPromoUsagesAsync(Guid promotionId, Guid customerUserId)
    {
        return await _bookingRepository.CountAsync(b =>
            b.PromotionId == promotionId &&
            b.GuestId == customerUserId &&
            b.BookingStatus != BookingStatus.Cancelled &&
            b.BookingStatus != BookingStatus.Rejected);
    }

    private async Task<List<CustomerAvailablePromotionDto>> GetAvailablePromotionsInternalAsync(
        Hotel hotel,
        Guid roomTypeId,
        Guid? ratePlanId,
        DateTime checkInDate,
        DateTime checkOutDate,
        int nights,
        decimal originalTotalAmount,
        Guid customerUserId)
    {
        if (_promotionRepository == null || _promotionDomainService == null)
        {
            return new List<CustomerAvailablePromotionDto>();
        }

        var hotelToday = HotelTimeZoneHelper.GetHotelNow(Clock.Now, hotel.TimeZoneId).Date;
        var candidates = await _promotionRepository.GetListAsync(p =>
            p.HotelId == hotel.Id &&
            p.IsActive &&
            p.EndDate >= hotelToday);

        if (candidates.Count == 0)
        {
            return new List<CustomerAvailablePromotionDto>();
        }

        var candidateIds = candidates.Select(c => c.Id).ToList();
        var customerBookings = await _bookingRepository.GetListAsync(b =>
            b.GuestId == customerUserId &&
            b.PromotionId.HasValue &&
            candidateIds.Contains(b.PromotionId.Value) &&
            b.BookingStatus != BookingStatus.Cancelled &&
            b.BookingStatus != BookingStatus.Rejected);

        var usageByPromo = customerBookings
            .GroupBy(b => b.PromotionId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());

        var hasRoomTypeScoped = candidates.Any(c => c.ScopeType == PromotionScopeType.SpecificRoomTypes);
        var hasRatePlanScoped = candidates.Any(c => c.ScopeType == PromotionScopeType.SpecificRatePlans);
        var roomTypeNames = hasRoomTypeScoped
            ? (await _roomTypeRepository.GetListAsync(rt => rt.HotelId == hotel.Id)).ToDictionary(rt => rt.Id, rt => rt.Name)
            : new Dictionary<Guid, string>();
        var ratePlanNames = hasRatePlanScoped
            ? (await _ratePlanRepository.GetListAsync()).ToDictionary(rp => rp.Id, rp => rp.Name)
            : new Dictionary<Guid, string>();

        List<string> ResolveTargetNames(Promotion p)
        {
            var ids = _promotionDomainService.ParseTargetIds(p.TargetIdsJson);
            if (p.ScopeType == PromotionScopeType.SpecificRoomTypes)
            {
                return ids.Where(roomTypeNames.ContainsKey).Select(id => roomTypeNames[id]).ToList();
            }
            if (p.ScopeType == PromotionScopeType.SpecificRatePlans)
            {
                return ids.Where(ratePlanNames.ContainsKey).Select(id => ratePlanNames[id]).ToList();
            }
            return new List<string>();
        }

        var result = new List<CustomerAvailablePromotionDto>();
        foreach (var promo in candidates)
        {
            var usedByCustomer = usageByPromo.GetValueOrDefault(promo.Id, 0);
            var targetNames = ResolveTargetNames(promo);
            try
            {
                var eval = _promotionDomainService.EvaluateAndCalculateDiscount(
                    promo,
                    hotel.Id,
                    roomTypeId,
                    ratePlanId,
                    checkInDate,
                    checkOutDate,
                    nights,
                    originalTotalAmount,
                    hotelToday,
                    usedByCustomer);

                result.Add(new CustomerAvailablePromotionDto
                {
                    Id = promo.Id,
                    Code = promo.Code,
                    Name = promo.Name,
                    Description = promo.Description,
                    DiscountType = promo.DiscountType,
                    DiscountValue = promo.DiscountValue,
                    MaxDiscountAmount = promo.MaxDiscountAmount,
                    StartDate = promo.StartDate,
                    EndDate = promo.EndDate,
                    MinOrderAmount = promo.MinOrderAmount,
                    MinNights = promo.MinNights,
                    MaxUsageCount = promo.MaxUsageCount,
                    UsedCount = promo.UsedCount,
                    MaxUsagePerCustomer = promo.MaxUsagePerCustomer,
                    ScopeType = promo.ScopeType,
                    TargetNames = targetNames,
                    EstimatedDiscountAmount = eval.DiscountAmount,
                    FinalTotalAmount = eval.FinalTotalAmount,
                    IsEligible = true,
                    IneligibleReasonCode = null
                });
            }
            catch (BusinessException ex)
            {
                result.Add(new CustomerAvailablePromotionDto
                {
                    Id = promo.Id,
                    Code = promo.Code,
                    Name = promo.Name,
                    Description = promo.Description,
                    DiscountType = promo.DiscountType,
                    DiscountValue = promo.DiscountValue,
                    MaxDiscountAmount = promo.MaxDiscountAmount,
                    StartDate = promo.StartDate,
                    EndDate = promo.EndDate,
                    MinOrderAmount = promo.MinOrderAmount,
                    MinNights = promo.MinNights,
                    MaxUsageCount = promo.MaxUsageCount,
                    UsedCount = promo.UsedCount,
                    MaxUsagePerCustomer = promo.MaxUsagePerCustomer,
                    ScopeType = promo.ScopeType,
                    TargetNames = targetNames,
                    EstimatedDiscountAmount = 0m,
                    FinalTotalAmount = originalTotalAmount,
                    IsEligible = false,
                    IneligibleReasonCode = ex.Code
                });
            }
        }

        return result
            .OrderByDescending(x => x.IsEligible)
            .ThenByDescending(x => x.EstimatedDiscountAmount)
            .ThenBy(x => x.StartDate)
            .ThenBy(x => x.EndDate)
            .ToList();
    }

    private async Task<int> CountActiveCustomerPlatformPromoUsagesAsync(Guid platformPromotionId, Guid customerUserId)
    {
        return await _bookingRepository.CountAsync(b =>
            b.PlatformPromotionId == platformPromotionId &&
            b.GuestId == customerUserId &&
            b.BookingStatus != BookingStatus.Cancelled &&
            b.BookingStatus != BookingStatus.Rejected);
    }

    private async Task<PlatformPromotionEvaluationResult> EvaluatePlatformPromotionInternalAsync(
        string normalizedPlatformCode,
        Guid currentUserId,
        DateTime checkInDate,
        DateTime checkOutDate,
        int nights,
        decimal originalTotalAmount,
        decimal hotelDiscountAmount)
    {
        if (_platformPromotionRepository == null ||
            _claimedPromotionRepository == null ||
            _promotionDomainService == null)
        {
            throw new BusinessException("BookingHotel:PlatformPromotionNotFound");
        }

        PlatformPromotion? platformPromo;
        bool isClaimed;
        using (CurrentTenant.Change(null))
        {
            platformPromo = await _platformPromotionRepository.FirstOrDefaultAsync(p =>
                p.Code == normalizedPlatformCode);

            isClaimed = platformPromo != null && await _claimedPromotionRepository.AnyAsync(c =>
                c.UserId == currentUserId && c.PlatformPromotionId == platformPromo.Id);
        }

        var customerUsedCount = platformPromo != null
            ? await CountActiveCustomerPlatformPromoUsagesAsync(platformPromo.Id, currentUserId)
            : 0;
        var platformToday = HotelTimeZoneHelper.GetHotelDate(Clock.Now, HotelTimeZoneHelper.DefaultTimeZoneId);

        return _promotionDomainService.EvaluatePlatformDiscount(
            platformPromo,
            isClaimed,
            checkInDate,
            checkOutDate,
            nights,
            originalTotalAmount,
            hotelDiscountAmount,
            platformToday,
            customerUsedCount);
    }

    private async Task<List<CustomerClaimedCheckoutPromotionDto>> GetClaimedPlatformPromotionsInternalAsync(
        DateTime checkInDate,
        DateTime checkOutDate,
        int nights,
        decimal originalTotalAmount,
        Guid currentUserId)
    {
        if (_platformPromotionRepository == null ||
            _claimedPromotionRepository == null ||
            _promotionDomainService == null)
        {
            return new List<CustomerClaimedCheckoutPromotionDto>();
        }

        var platformToday = HotelTimeZoneHelper.GetHotelDate(Clock.Now, HotelTimeZoneHelper.DefaultTimeZoneId);
        List<CustomerClaimedPromotion> claims;
        Dictionary<Guid, PlatformPromotion> promosById;

        using (CurrentTenant.Change(null))
        {
            claims = (await _claimedPromotionRepository.GetListAsync(c => c.UserId == currentUserId))
                .OrderByDescending(c => c.CreationTime)
                .ToList();

            if (claims.Count == 0)
            {
                return new List<CustomerClaimedCheckoutPromotionDto>();
            }

            var promoIds = claims.Select(c => c.PlatformPromotionId).Distinct().ToList();
            var promos = await _platformPromotionRepository.GetListAsync(p =>
                promoIds.Contains(p.Id) && p.IsActive && p.EndDate >= platformToday);
            promosById = promos.ToDictionary(p => p.Id);
        }

        if (promosById.Count == 0)
        {
            return new List<CustomerClaimedCheckoutPromotionDto>();
        }

        var activeIds = promosById.Keys.ToList();
        var usedBookings = await _bookingRepository.GetListAsync(b =>
            b.GuestId == currentUserId &&
            b.PlatformPromotionId.HasValue &&
            activeIds.Contains(b.PlatformPromotionId.Value) &&
            b.BookingStatus != BookingStatus.Cancelled &&
            b.BookingStatus != BookingStatus.Rejected);

        var usageByPromo = usedBookings
            .GroupBy(b => b.PlatformPromotionId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());

        var result = new List<CustomerClaimedCheckoutPromotionDto>();
        foreach (var claim in claims)
        {
            if (!promosById.TryGetValue(claim.PlatformPromotionId, out var promo))
            {
                continue;
            }

            if (promo.MaxUsageCount.HasValue && promo.UsedCount >= promo.MaxUsageCount.Value)
            {
                continue;
            }

            var usedByCustomer = usageByPromo.GetValueOrDefault(promo.Id, 0);
            if (promo.MaxUsagePerCustomer.HasValue && usedByCustomer >= promo.MaxUsagePerCustomer.Value)
            {
                continue;
            }

            try
            {
                var eval = _promotionDomainService.EvaluatePlatformDiscount(
                    promo,
                    isClaimedInWallet: true,
                    checkInDate,
                    checkOutDate,
                    nights,
                    originalTotalAmount,
                    hotelDiscountAmount: 0m,
                    platformToday,
                    usedByCustomer);

                result.Add(new CustomerClaimedCheckoutPromotionDto
                {
                    Id = promo.Id,
                    Code = promo.Code,
                    Name = promo.Name,
                    Description = promo.Description,
                    DiscountType = promo.DiscountType,
                    DiscountValue = promo.DiscountValue,
                    MaxDiscountAmount = promo.MaxDiscountAmount,
                    StartDate = promo.StartDate,
                    EndDate = promo.EndDate,
                    MinOrderAmount = promo.MinOrderAmount,
                    MinNights = promo.MinNights,
                    MaxUsageCount = promo.MaxUsageCount,
                    UsedCount = promo.UsedCount,
                    MaxUsagePerCustomer = promo.MaxUsagePerCustomer,
                    CustomerUsedCount = usedByCustomer,
                    ClaimedAt = claim.CreationTime,
                    EstimatedDiscountAmount = eval.PlatformDiscountAmount,
                    FinalTotalAmount = eval.FinalTotalAmount,
                    IsEligible = true,
                    IneligibleReasonCode = null
                });
            }
            catch (BusinessException ex)
            {
                result.Add(new CustomerClaimedCheckoutPromotionDto
                {
                    Id = promo.Id,
                    Code = promo.Code,
                    Name = promo.Name,
                    Description = promo.Description,
                    DiscountType = promo.DiscountType,
                    DiscountValue = promo.DiscountValue,
                    MaxDiscountAmount = promo.MaxDiscountAmount,
                    StartDate = promo.StartDate,
                    EndDate = promo.EndDate,
                    MinOrderAmount = promo.MinOrderAmount,
                    MinNights = promo.MinNights,
                    MaxUsageCount = promo.MaxUsageCount,
                    UsedCount = promo.UsedCount,
                    MaxUsagePerCustomer = promo.MaxUsagePerCustomer,
                    CustomerUsedCount = usedByCustomer,
                    ClaimedAt = claim.CreationTime,
                    EstimatedDiscountAmount = 0m,
                    FinalTotalAmount = originalTotalAmount,
                    IsEligible = false,
                    IneligibleReasonCode = ex.Code
                });
            }
        }

        return result
            .OrderByDescending(x => x.IsEligible)
            .ThenByDescending(x => x.EstimatedDiscountAmount)
            .ThenByDescending(x => x.ClaimedAt)
            .ToList();
    }

    private sealed class SelectionEvaluationResult
    {
        public Hotel Hotel { get; init; } = null!;
        public string? HotelThumbnailUrl { get; init; }
        public RoomType RoomType { get; init; } = null!;
        public PublicRoomTypeAvailabilityResult Availability { get; init; } = null!;
        public PublicRatePlanQuoteResult? SelectedQuote { get; init; }
    }

    private sealed class BookingPricingSnapshot
    {
        public string HotelName { get; set; } = string.Empty;
        public string HotelCity { get; set; } = string.Empty;
        public string HotelAddress { get; set; } = string.Empty;
        public string HotelPhone { get; set; } = string.Empty;
        public string HotelEmail { get; set; } = string.Empty;
        public int HotelStarRating { get; set; }
        public string? HotelThumbnailUrl { get; set; }
        public string StandardCheckInTime { get; set; } = "14:00";
        public string StandardCheckOutTime { get; set; } = "12:00";
        public string? HouseRules { get; set; }
        public string RoomTypeName { get; set; } = string.Empty;
        public bool IsRefundable { get; set; }
        public int CancellationCutoffHours { get; set; }
        public bool IncludesBreakfast { get; set; }
        public List<PublicDailyPriceDto> DailyPrices { get; set; } = new();
    }
}
