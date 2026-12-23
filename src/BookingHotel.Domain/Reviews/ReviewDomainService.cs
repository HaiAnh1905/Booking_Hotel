using System;
using System.Collections.Generic;
using System.Linq;
using BookingHotel.Bookings;
using Volo.Abp;
using Volo.Abp.Domain.Services;

namespace BookingHotel.Reviews;

public sealed class HotelReviewSummaryComputation
{
    public double? AverageOverallScore { get; init; }
    public int TotalCount { get; init; }
    public double? AverageCleanlinessScore { get; init; }
    public double? AverageStaffScore { get; init; }
    public double? AverageAmenitiesScore { get; init; }
    public double? AverageLocationScore { get; init; }
    public Dictionary<int, int> StarDistribution { get; init; } = new();
}

public class ReviewDomainService : DomainService
{
    public const int SubmissionWindowDays = 30;
    public const int EditWindowDays = 7;
    public const int MaxEditCount = 1;
    public const int MinCommentLength = 10;
    public const int MaxCommentLength = 4000;
    public const int MinHideReasonLength = 5;
    public const int MaxHideReasonLength = 500;
    public const int MinReportReasonLength = 5;
    public const int MaxReportReasonLength = 500;

    public double ComputeOverallScore(int cleanliness, int staff, int amenities, int location)
    {
        ValidateScores(cleanliness, staff, amenities, location);
        return Math.Round((cleanliness + staff + amenities + location) / 4.0, 1);
    }

    public void ValidateScores(int cleanliness, int staff, int amenities, int location)
    {
        if (cleanliness < 1 || cleanliness > 5 ||
            staff < 1 || staff > 5 ||
            amenities < 1 || amenities > 5 ||
            location < 1 || location > 5)
        {
            throw new BusinessException("BookingHotel:ReviewInvalidScore");
        }
    }

    public string ValidateAndNormalizeComment(string? rawComment)
    {
        var trimmed = rawComment?.Trim() ?? string.Empty;
        if (trimmed.Length < MinCommentLength || trimmed.Length > MaxCommentLength)
        {
            throw new BusinessException("BookingHotel:ReviewCommentInvalidLength")
                .WithData("MinLength", MinCommentLength)
                .WithData("MaxLength", MaxCommentLength);
        }

        return trimmed;
    }

    public string ValidateAndNormalizeHideReason(string? rawReason)
    {
        var trimmed = rawReason?.Trim() ?? string.Empty;
        if (trimmed.Length < MinHideReasonLength || trimmed.Length > MaxHideReasonLength)
        {
            throw new BusinessException("BookingHotel:ReviewHideReasonRequired")
                .WithData("MinLength", MinHideReasonLength);
        }

        return trimmed;
    }

    public bool IsWithinSubmissionWindow(Booking booking, DateTime now)
    {
        var referenceTime = booking.ActualCheckOutTime ?? booking.CheckOutDate;
        return now <= referenceTime.AddDays(SubmissionWindowDays);
    }

    public void ValidateCanSubmitForBooking(Booking booking, Guid currentUserId, DateTime now, bool alreadyReviewed)
    {
        if (!booking.GuestId.HasValue || booking.GuestId.Value != currentUserId)
        {
            throw new BusinessException("BookingHotel:ReviewBookingNotOwned");
        }

        if (booking.BookingStatus != BookingStatus.Completed)
        {
            throw new BusinessException("BookingHotel:ReviewBookingNotCompleted");
        }

        if (alreadyReviewed)
        {
            throw new BusinessException("BookingHotel:ReviewAlreadySubmitted");
        }

        if (!IsWithinSubmissionWindow(booking, now))
        {
            throw new BusinessException("BookingHotel:ReviewSubmissionWindowExpired")
                .WithData("Days", SubmissionWindowDays);
        }
    }

    public bool CanEditReview(Review review, Guid currentUserId, DateTime now)
    {
        return review.GuestId == currentUserId &&
               !review.IsHidden &&
               review.EditCount < MaxEditCount &&
               now <= review.CreationTime.AddDays(EditWindowDays);
    }

    public void ValidateCanEdit(Review review, Guid currentUserId, DateTime now)
    {
        if (review.GuestId != currentUserId)
        {
            throw new BusinessException("BookingHotel:ReviewNotOwned");
        }

        if (review.IsHidden)
        {
            throw new BusinessException("BookingHotel:ReviewCannotEditHidden");
        }

        if (review.EditCount >= MaxEditCount)
        {
            throw new BusinessException("BookingHotel:ReviewEditLimitReached");
        }

        if (now > review.CreationTime.AddDays(EditWindowDays))
        {
            throw new BusinessException("BookingHotel:ReviewEditWindowExpired")
                .WithData("Days", EditWindowDays);
        }
    }

    public List<string> ValidateAndNormalizePhotoUrls(IEnumerable<string>? rawPhotoUrls)
    {
        if (rawPhotoUrls == null)
        {
            return new List<string>();
        }

        var normalized = rawPhotoUrls
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Select(u => u.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (normalized.Count > ReviewPhotoConsts.MaxPhotos)
        {
            throw new BusinessException("BookingHotel:ReviewTooManyPhotos")
                .WithData("MaxPhotos", ReviewPhotoConsts.MaxPhotos);
        }

        foreach (var url in normalized)
        {
            if (!url.StartsWith(ReviewPhotoConsts.PhotoApiPrefix, StringComparison.OrdinalIgnoreCase))
            {
                throw new BusinessException("BookingHotel:ReviewInvalidPhotoUrl");
            }
        }

        return normalized;
    }

    public void ValidateCanDelete(Review review, Guid currentUserId)
    {
        if (review.GuestId != currentUserId)
        {
            throw new BusinessException("BookingHotel:ReviewNotOwned");
        }

        if (review.IsHidden)
        {
            throw new BusinessException("BookingHotel:ReviewCannotDeleteHidden");
        }
    }

    public string ValidateCanReport(Review review, Guid reporterUserId, bool alreadyReported, string? rawReason)
    {
        if (review.IsHidden)
        {
            throw new BusinessException("BookingHotel:ReviewAlreadyHidden");
        }

        if (review.GuestId == reporterUserId)
        {
            throw new BusinessException("BookingHotel:ReviewCannotReportOwn");
        }

        if (alreadyReported)
        {
            throw new BusinessException("BookingHotel:ReviewAlreadyReported");
        }

        var trimmed = rawReason?.Trim() ?? string.Empty;
        if (trimmed.Length < MinReportReasonLength || trimmed.Length > MaxReportReasonLength)
        {
            throw new BusinessException("BookingHotel:ReviewReportReasonRequired")
                .WithData("MinLength", MinReportReasonLength);
        }

        return trimmed;
    }

    public static int ResolveStarBucket(double overallScore)
    {
        return Math.Clamp((int)Math.Round(overallScore, MidpointRounding.AwayFromZero), 1, 5);
    }

    public HotelReviewSummaryComputation BuildHotelSummary(IReadOnlyList<Review> visibleReviews)
    {
        var distribution = new Dictionary<int, int>
        {
            [5] = 0,
            [4] = 0,
            [3] = 0,
            [2] = 0,
            [1] = 0
        };

        if (visibleReviews == null || visibleReviews.Count == 0)
        {
            return new HotelReviewSummaryComputation
            {
                TotalCount = 0,
                StarDistribution = distribution
            };
        }

        foreach (var r in visibleReviews)
        {
            var bucket = ResolveStarBucket(r.OverallScore);
            distribution[bucket] = distribution.GetValueOrDefault(bucket) + 1;
        }

        return new HotelReviewSummaryComputation
        {
            TotalCount = visibleReviews.Count,
            AverageOverallScore = Math.Round(visibleReviews.Average(r => r.OverallScore), 1),
            AverageCleanlinessScore = Math.Round(visibleReviews.Average(r => (double)r.CleanlinessScore), 1),
            AverageStaffScore = Math.Round(visibleReviews.Average(r => (double)r.StaffScore), 1),
            AverageAmenitiesScore = Math.Round(visibleReviews.Average(r => (double)r.AmenitiesScore), 1),
            AverageLocationScore = Math.Round(visibleReviews.Average(r => (double)r.LocationScore), 1),
            StarDistribution = distribution
        };
    }
}
