using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Hotels;
using BookingHotel.Notifications;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Content;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Users;

namespace BookingHotel.Reviews;

[RemoteService(IsEnabled = false)]
[Authorize]
public class CustomerReviewAppService : BookingHotelAppService, ICustomerReviewAppService
{
    private static readonly HashSet<string> AllowedPhotoMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/jpg",
        "image/png",
        "image/webp"
    };

    private readonly IRepository<Review, Guid> _reviewRepository;
    private readonly IRepository<ReviewReport, Guid> _reviewReportRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly ReviewDomainService _reviewDomainService;
    private readonly IStaffNotificationPublisher? _staffNotificationPublisher;

    public CustomerReviewAppService(
        IRepository<Review, Guid> reviewRepository,
        IRepository<ReviewReport, Guid> reviewReportRepository,
        IRepository<Booking, Guid> bookingRepository,
        IRepository<Hotel, Guid> hotelRepository,
        ReviewDomainService reviewDomainService,
        IStaffNotificationPublisher? staffNotificationPublisher = null)
    {
        _reviewRepository = reviewRepository;
        _reviewReportRepository = reviewReportRepository;
        _bookingRepository = bookingRepository;
        _hotelRepository = hotelRepository;
        _reviewDomainService = reviewDomainService;
        _staffNotificationPublisher = staffNotificationPublisher;
    }

    public async Task<List<CustomerReviewDto>> GetMyReviewsAsync()
    {
        var userId = CurrentUser.GetId();
        var now = Clock.Now;

        using (DataFilter.Disable<IMultiTenant>())
        {
            var reviews = (await _reviewRepository.GetListAsync(r => r.GuestId == userId))
                .OrderByDescending(r => r.CreationTime)
                .ToList();

            if (reviews.Count == 0)
            {
                return new List<CustomerReviewDto>();
            }

            var bookingIds = reviews.Select(r => r.BookingId).Distinct().ToList();
            var hotelIds = reviews.Select(r => r.HotelId).Distinct().ToList();

            var bookings = (await _bookingRepository.GetListAsync(b => bookingIds.Contains(b.Id)))
                .ToDictionary(b => b.Id);
            var hotels = (await _hotelRepository.GetListAsync(h => hotelIds.Contains(h.Id)))
                .ToDictionary(h => h.Id);

            return reviews.Select(r =>
            {
                bookings.TryGetValue(r.BookingId, out var booking);
                hotels.TryGetValue(r.HotelId, out var hotel);
                return MapCustomerReviewDto(r, booking, hotel, userId, now);
            }).ToList();
        }
    }

    public async Task<CustomerReviewDto> CreateAsync(CreateCustomerReviewDto input)
    {
        var userId = CurrentUser.GetId();
        var now = Clock.Now;

        _reviewDomainService.ValidateScores(
            input.CleanlinessScore,
            input.StaffScore,
            input.AmenitiesScore,
            input.LocationScore);
        var normalizedComment = _reviewDomainService.ValidateAndNormalizeComment(input.Comment);
        var normalizedPhotos = _reviewDomainService.ValidateAndNormalizePhotoUrls(input.PhotoUrls);

        using (DataFilter.Disable<IMultiTenant>())
        {
            var booking = await _bookingRepository.FindAsync(input.BookingId);
            if (booking == null)
            {
                throw new EntityNotFoundException(typeof(Booking), input.BookingId);
            }

            var alreadyReviewed = await _reviewRepository.AnyAsync(r => r.BookingId == booking.Id);
            _reviewDomainService.ValidateCanSubmitForBooking(booking, userId, now, alreadyReviewed);

            var review = new Review(
                id: GuidGenerator.Create(),
                hotelId: booking.HotelId,
                guestId: userId,
                bookingId: booking.Id,
                cleanlinessScore: input.CleanlinessScore,
                staffScore: input.StaffScore,
                amenitiesScore: input.AmenitiesScore,
                locationScore: input.LocationScore,
                comment: normalizedComment,
                tenantId: booking.TenantId,
                isAnonymous: input.IsAnonymous,
                photoUrls: normalizedPhotos);

            await _reviewRepository.InsertAsync(review, autoSave: true);

            var hotel = await _hotelRepository.FindAsync(booking.HotelId);

            // F2: Phát thông báo non-blocking tới HotelManager (StaffNotificationCategory.ComplaintAndSla)
            if (_staffNotificationPublisher != null)
            {
                try
                {
                    var guestDisplay = input.IsAnonymous
                        ? L["Reviews:AnonymousGuest"].Value
                        : (booking.GuestFullName ?? CurrentUser.UserName ?? "Guest");

                    await _staffNotificationPublisher.PublishAsync(new StaffNotificationPublishRequest
                    {
                        TargetRole = StaffNotificationTargetRole.HotelManager,
                        TenantId = booking.TenantId,
                        HotelId = booking.HotelId,
                        ActorUserId = userId,
                        Category = StaffNotificationCategory.ComplaintAndSla,
                        EventType = StaffNotificationEventType.CustomerReviewSubmitted,
                        Severity = review.OverallScore <= 2.5
                            ? StaffNotificationSeverity.Warning
                            : StaffNotificationSeverity.Info,
                        Parameters = new Dictionary<string, string?>
                        {
                            ["guestName"] = guestDisplay,
                            ["bookingCode"] = booking.BookingCode,
                            ["score"] = review.OverallScore.ToString("0.0", CultureInfo.InvariantCulture)
                        },
                        ActionUrl = "/manager/reviews",
                        RelatedEntityId = review.Id,
                        DeduplicationKey = $"review-submitted-{review.Id:N}"
                    });
                }
                catch
                {
                    // BR-005: Non-blocking notification failure
                }
            }

            return MapCustomerReviewDto(review, booking, hotel, userId, now);
        }
    }

    public async Task<CustomerReviewDto> UpdateAsync(Guid id, UpdateCustomerReviewDto input)
    {
        var userId = CurrentUser.GetId();
        var now = Clock.Now;

        _reviewDomainService.ValidateScores(
            input.CleanlinessScore,
            input.StaffScore,
            input.AmenitiesScore,
            input.LocationScore);
        var normalizedComment = _reviewDomainService.ValidateAndNormalizeComment(input.Comment);
        var normalizedPhotos = input.PhotoUrls != null
            ? _reviewDomainService.ValidateAndNormalizePhotoUrls(input.PhotoUrls)
            : null;

        using (DataFilter.Disable<IMultiTenant>())
        {
            var review = await _reviewRepository.FindAsync(id);
            if (review == null)
            {
                throw new EntityNotFoundException(typeof(Review), id);
            }

            _reviewDomainService.ValidateCanEdit(review, userId, now);

            review.UpdateReview(
                cleanlinessScore: input.CleanlinessScore,
                staffScore: input.StaffScore,
                amenitiesScore: input.AmenitiesScore,
                locationScore: input.LocationScore,
                comment: normalizedComment,
                isAnonymous: input.IsAnonymous,
                editedAt: now,
                photoUrls: normalizedPhotos);

            await _reviewRepository.UpdateAsync(review, autoSave: true);

            var booking = await _bookingRepository.FindAsync(review.BookingId);
            var hotel = await _hotelRepository.FindAsync(review.HotelId);
            return MapCustomerReviewDto(review, booking, hotel, userId, now);
        }
    }

    public async Task DeleteAsync(Guid id)
    {
        var userId = CurrentUser.GetId();

        using (DataFilter.Disable<IMultiTenant>())
        {
            var review = await _reviewRepository.FindAsync(id);
            if (review == null)
            {
                throw new EntityNotFoundException(typeof(Review), id);
            }

            _reviewDomainService.ValidateCanDelete(review, userId);

            // Soft-delete preserves audit trail; filtered unique index allows future compliance checks
            await _reviewRepository.DeleteAsync(review, autoSave: true);
        }
    }

    public async Task<UploadReviewPhotoResultDto> UploadPhotoAsync(IRemoteStreamContent file)
    {
        if (file == null)
        {
            throw new UserFriendlyException(L["Reviews:PhotoRequired"]);
        }

        var contentType = file.ContentType?.Trim() ?? string.Empty;
        if (!AllowedPhotoMimeTypes.Contains(contentType))
        {
            throw new UserFriendlyException(L["Reviews:PhotoInvalidFormat"]);
        }

        if (file.ContentLength.HasValue && file.ContentLength.Value > ReviewPhotoConsts.MaxPhotoSizeBytes)
        {
            throw new UserFriendlyException(L["Reviews:PhotoTooLarge"]);
        }

        await using var ms = new MemoryStream();
        await file.GetStream().CopyToAsync(ms);
        var bytes = ms.ToArray();

        if (bytes.Length == 0)
        {
            throw new UserFriendlyException(L["Reviews:PhotoRequired"]);
        }

        if (bytes.Length > ReviewPhotoConsts.MaxPhotoSizeBytes)
        {
            throw new UserFriendlyException(L["Reviews:PhotoTooLarge"]);
        }

        var ext = DetectSafeImageExtension(bytes);
        if (ext == null)
        {
            throw new UserFriendlyException(L["Reviews:PhotoInvalidFormat"]);
        }

        var userId = CurrentUser.GetId();
        var photosDir = ReviewPhotoConsts.GetPhotosDirectoryPath();
        Directory.CreateDirectory(photosDir);

        var fileName = $"rev_{userId:N}_{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(photosDir, fileName);
        await File.WriteAllBytesAsync(fullPath, bytes);

        return new UploadReviewPhotoResultDto
        {
            PhotoUrl = $"{ReviewPhotoConsts.PhotoApiPrefix}{fileName}"
        };
    }

    public async Task<ReportReviewResultDto> ReportAsync(Guid reviewId, ReportReviewDto input)
    {
        var reporterUserId = CurrentUser.GetId();
        var now = Clock.Now;

        using (DataFilter.Disable<IMultiTenant>())
        {
            var review = await _reviewRepository.FindAsync(reviewId);
            if (review == null)
            {
                throw new EntityNotFoundException(typeof(Review), reviewId);
            }

            var alreadyReported = await _reviewReportRepository.AnyAsync(r =>
                r.ReviewId == reviewId && r.ReporterUserId == reporterUserId);
            var normalizedReason = _reviewDomainService.ValidateCanReport(review, reporterUserId, alreadyReported, input?.Reason);

            var report = new ReviewReport(
                id: GuidGenerator.Create(),
                reviewId: review.Id,
                hotelId: review.HotelId,
                reporterUserId: reporterUserId,
                reason: normalizedReason,
                tenantId: review.TenantId);

            await _reviewReportRepository.InsertAsync(report, autoSave: true);

            review.RecordReport(normalizedReason, now);
            await _reviewRepository.UpdateAsync(review, autoSave: true);

            if (_staffNotificationPublisher != null)
            {
                try
                {
                    var booking = await _bookingRepository.FindAsync(review.BookingId);
                    await _staffNotificationPublisher.PublishAsync(new StaffNotificationPublishRequest
                    {
                        TargetRole = StaffNotificationTargetRole.HotelManager,
                        TenantId = review.TenantId,
                        HotelId = review.HotelId,
                        ActorUserId = reporterUserId,
                        Category = StaffNotificationCategory.ComplaintAndSla,
                        EventType = StaffNotificationEventType.CustomerReviewReported,
                        Severity = StaffNotificationSeverity.Warning,
                        Parameters = new Dictionary<string, string?>
                        {
                            ["bookingCode"] = booking?.BookingCode ?? "N/A",
                            ["reason"] = normalizedReason,
                            ["reportCount"] = review.ReportCount.ToString(CultureInfo.InvariantCulture)
                        },
                        ActionUrl = "/manager/reviews",
                        RelatedEntityId = review.Id,
                        DeduplicationKey = $"review-reported-{report.Id:N}"
                    });
                }
                catch
                {
                    // Non-blocking notification failure
                }
            }

            return new ReportReviewResultDto
            {
                ReportCount = review.ReportCount
            };
        }
    }

    private CustomerReviewDto MapCustomerReviewDto(
        Review review,
        Booking? booking,
        Hotel? hotel,
        Guid currentUserId,
        DateTime now)
    {
        return new CustomerReviewDto
        {
            Id = review.Id,
            HotelId = review.HotelId,
            HotelName = hotel?.Name ?? string.Empty,
            BookingId = review.BookingId,
            BookingCode = booking?.BookingCode ?? string.Empty,
            CleanlinessScore = review.CleanlinessScore,
            StaffScore = review.StaffScore,
            AmenitiesScore = review.AmenitiesScore,
            LocationScore = review.LocationScore,
            OverallScore = review.OverallScore,
            Comment = review.Comment,
            PhotoUrls = review.GetPhotoUrls(),
            IsAnonymous = review.IsAnonymous,
            IsHidden = review.IsHidden,
            EditCount = review.EditCount,
            CanEdit = _reviewDomainService.CanEditReview(review, currentUserId, now),
            CanDelete = review.GuestId == currentUserId && !review.IsHidden,
            LastEditedAt = review.LastEditedAt,
            CreationTime = review.CreationTime,
            OfficialReply = review.OfficialReply,
            RepliedAt = review.RepliedAt
        };
    }

    private static string? DetectSafeImageExtension(byte[] bytes)
    {
        // JPEG: FF D8 FF
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
        {
            return ".jpg";
        }

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (bytes.Length >= 8 &&
            bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47 &&
            bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A)
        {
            return ".png";
        }

        // WebP: RIFF....WEBP
        if (bytes.Length >= 12 &&
            bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46 &&
            bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50)
        {
            return ".webp";
        }

        return null;
    }
}
