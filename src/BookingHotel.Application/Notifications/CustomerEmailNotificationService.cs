using System;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using Microsoft.Extensions.Logging;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Identity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace BookingHotel.Notifications;

/// <summary>
/// Non-blocking Transactional Outbox enqueue service for RM-023 customer emails.
/// Runs inside a RequiresNew unit of work and swallows any persistence error
/// so core booking, payment, and frontdesk operations never fail (BR-003).
/// </summary>
public class CustomerEmailNotificationService : ICustomerEmailNotificationService, ITransientDependency
{
    private readonly IRepository<CustomerEmailLog, Guid> _emailLogRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<IdentityUser, Guid> _userRepository;
    private readonly CustomerEmailDomainService _emailDomainService;
    private readonly CustomerEmailTemplateBuilder _templateBuilder;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IDataFilter _dataFilter;
    private readonly IGuidGenerator _guidGenerator;
    private readonly IClock _clock;
    private readonly ILogger<CustomerEmailNotificationService> _logger;

    public CustomerEmailNotificationService(
        IRepository<CustomerEmailLog, Guid> emailLogRepository,
        IRepository<Booking, Guid> bookingRepository,
        IRepository<IdentityUser, Guid> userRepository,
        CustomerEmailDomainService emailDomainService,
        CustomerEmailTemplateBuilder templateBuilder,
        IUnitOfWorkManager unitOfWorkManager,
        IDataFilter dataFilter,
        IGuidGenerator guidGenerator,
        IClock clock,
        ILogger<CustomerEmailNotificationService> logger)
    {
        _emailLogRepository = emailLogRepository;
        _bookingRepository = bookingRepository;
        _userRepository = userRepository;
        _emailDomainService = emailDomainService;
        _templateBuilder = templateBuilder;
        _unitOfWorkManager = unitOfWorkManager;
        _dataFilter = dataFilter;
        _guidGenerator = guidGenerator;
        _clock = clock;
        _logger = logger;
    }

    public async Task EnqueueEventSafeAsync(
        CustomerNotificationPublishRequest request,
        string? recipientEmail = null,
        string? language = null)
    {
        if (request == null || !_emailDomainService.IsEmailEligible(request.EventType))
        {
            return;
        }

        try
        {
            using var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true);

            var emailDedupKey = CustomerEmailDomainService.BuildEmailDeduplicationKey(request.DeduplicationKey);
            if (!string.IsNullOrWhiteSpace(emailDedupKey))
            {
                var exists = await _emailLogRepository.AnyAsync(x => x.DeduplicationKey == emailDedupKey);
                if (exists)
                {
                    return;
                }
            }

            var resolvedEmail = await ResolveRecipientEmailAsync(
                recipientEmail ?? request.RecipientEmail,
                request.BookingId,
                request.CustomerUserId);

            if (!CustomerEmailDomainService.IsValidEmail(resolvedEmail))
            {
                return;
            }

            var lang = CustomerEmailTemplateBuilder.NormalizeLanguage(language);
            var (subject, htmlBody) = _templateBuilder.Build(
                request.EventType,
                request.BookingId,
                request.BookingCode,
                request.Parameters,
                lang);

            var log = new CustomerEmailLog(
                id: _guidGenerator.Create(),
                recipientEmail: resolvedEmail!,
                eventType: request.EventType,
                language: lang,
                subject: subject,
                htmlBody: htmlBody,
                nextAttemptAtUtc: _clock.Now.ToUniversalTime(),
                customerUserId: request.CustomerUserId,
                bookingId: request.BookingId,
                bookingCode: request.BookingCode,
                hotelTenantId: request.HotelTenantId,
                hotelId: request.HotelId,
                deduplicationKey: emailDedupKey);

            await _emailLogRepository.InsertAsync(log, autoSave: true);
            await uow.CompleteAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to enqueue customer email for event {EventType} (booking {BookingId}).",
                request.EventType,
                request.BookingId);
        }
    }

    public async Task EnqueuePrebuiltSafeAsync(CustomerEmailPrebuiltRequest request)
    {
        if (request == null ||
            !_emailDomainService.IsEmailEligible(request.EventType) ||
            !CustomerEmailDomainService.IsValidEmail(request.RecipientEmail))
        {
            return;
        }

        try
        {
            using var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true);

            var emailDedupKey = CustomerEmailDomainService.BuildEmailDeduplicationKey(request.DeduplicationKey);
            if (!string.IsNullOrWhiteSpace(emailDedupKey))
            {
                var exists = await _emailLogRepository.AnyAsync(x => x.DeduplicationKey == emailDedupKey);
                if (exists)
                {
                    return;
                }
            }

            var log = new CustomerEmailLog(
                id: _guidGenerator.Create(),
                recipientEmail: request.RecipientEmail,
                eventType: request.EventType,
                language: CustomerEmailTemplateBuilder.NormalizeLanguage(request.Language),
                subject: request.Subject,
                htmlBody: request.HtmlBody,
                nextAttemptAtUtc: _clock.Now.ToUniversalTime(),
                customerUserId: request.CustomerUserId,
                bookingId: request.BookingId,
                bookingCode: request.BookingCode,
                hotelTenantId: request.HotelTenantId,
                hotelId: request.HotelId,
                deduplicationKey: emailDedupKey);

            await _emailLogRepository.InsertAsync(log, autoSave: true);
            await uow.CompleteAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to enqueue prebuilt customer email for event {EventType} (booking {BookingId}).",
                request.EventType,
                request.BookingId);
        }
    }

    private async Task<string?> ResolveRecipientEmailAsync(
        string? explicitEmail,
        Guid? bookingId,
        Guid? customerUserId)
    {
        if (CustomerEmailDomainService.IsValidEmail(explicitEmail))
        {
            return explicitEmail!.Trim();
        }

        using (_dataFilter.Disable<IMultiTenant>())
        {
            if (bookingId.HasValue && bookingId.Value != Guid.Empty)
            {
                var booking = await _bookingRepository.FindAsync(bookingId.Value);
                if (booking != null && CustomerEmailDomainService.IsValidEmail(booking.GuestEmail))
                {
                    return booking.GuestEmail.Trim();
                }

                if (!customerUserId.HasValue && booking?.GuestId.HasValue == true)
                {
                    customerUserId = booking.GuestId;
                }
            }

            if (customerUserId.HasValue && customerUserId.Value != Guid.Empty)
            {
                var user = await _userRepository.FindAsync(customerUserId.Value);
                if (user != null && CustomerEmailDomainService.IsValidEmail(user.Email))
                {
                    return user.Email.Trim();
                }
            }
        }

        return null;
    }
}
