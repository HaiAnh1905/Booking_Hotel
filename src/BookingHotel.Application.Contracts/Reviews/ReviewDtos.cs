using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Volo.Abp.Application.Dtos;

namespace BookingHotel.Reviews;

public class CreateCustomerReviewDto
{
    [Required]
    public Guid BookingId { get; set; }

    [Range(1, 5)]
    public int CleanlinessScore { get; set; }

    [Range(1, 5)]
    public int StaffScore { get; set; }

    [Range(1, 5)]
    public int AmenitiesScore { get; set; }

    [Range(1, 5)]
    public int LocationScore { get; set; }

    [Required]
    [StringLength(4000, MinimumLength = 10)]
    public string Comment { get; set; } = string.Empty;

    public bool IsAnonymous { get; set; }

    public List<string>? PhotoUrls { get; set; }
}

public class UpdateCustomerReviewDto
{
    [Range(1, 5)]
    public int CleanlinessScore { get; set; }

    [Range(1, 5)]
    public int StaffScore { get; set; }

    [Range(1, 5)]
    public int AmenitiesScore { get; set; }

    [Range(1, 5)]
    public int LocationScore { get; set; }

    [Required]
    [StringLength(4000, MinimumLength = 10)]
    public string Comment { get; set; } = string.Empty;

    public bool IsAnonymous { get; set; }

    public List<string>? PhotoUrls { get; set; }
}

public class UploadReviewPhotoResultDto
{
    public string PhotoUrl { get; set; } = string.Empty;
}

public class ReportReviewDto
{
    [Required]
    [StringLength(500, MinimumLength = 5)]
    public string Reason { get; set; } = string.Empty;
}

public class ReportReviewResultDto
{
    public int ReportCount { get; set; }
}

public class CustomerReviewDto
{
    public Guid Id { get; set; }
    public Guid HotelId { get; set; }
    public string HotelName { get; set; } = string.Empty;
    public Guid BookingId { get; set; }
    public string BookingCode { get; set; } = string.Empty;
    public int CleanlinessScore { get; set; }
    public int StaffScore { get; set; }
    public int AmenitiesScore { get; set; }
    public int LocationScore { get; set; }
    public double OverallScore { get; set; }
    public string Comment { get; set; } = string.Empty;
    public List<string> PhotoUrls { get; set; } = new();
    public bool IsAnonymous { get; set; }
    public bool IsHidden { get; set; }
    public int EditCount { get; set; }
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public DateTime? LastEditedAt { get; set; }
    public DateTime CreationTime { get; set; }
    public string? OfficialReply { get; set; }
    public DateTime? RepliedAt { get; set; }
}

public class GetPublicHotelReviewsInput : PagedResultRequestDto
{
    public GetPublicHotelReviewsInput()
    {
        MaxResultCount = 6;
    }

    [Range(1, 5)]
    public int? RatingBucket { get; set; }

    public PublicReviewSortBy SortBy { get; set; } = PublicReviewSortBy.Newest;
}

public class PublicHotelReviewSummaryDto
{
    public double? AverageOverallScore { get; set; }
    public int TotalCount { get; set; }
    public double? AverageCleanlinessScore { get; set; }
    public double? AverageStaffScore { get; set; }
    public double? AverageAmenitiesScore { get; set; }
    public double? AverageLocationScore { get; set; }
    public Dictionary<int, int> StarDistribution { get; set; } = new();
}

public class PublicHotelReviewItemDto
{
    public Guid Id { get; set; }
    public string GuestDisplayName { get; set; } = string.Empty;
    public bool IsAnonymous { get; set; }
    public string? GuestAvatarUrl { get; set; }
    public string? RoomTypeName { get; set; }
    public DateTime StayCheckInDate { get; set; }
    public DateTime StayCheckOutDate { get; set; }
    public int CleanlinessScore { get; set; }
    public int StaffScore { get; set; }
    public int AmenitiesScore { get; set; }
    public int LocationScore { get; set; }
    public double OverallScore { get; set; }
    public string Comment { get; set; } = string.Empty;
    public List<string> PhotoUrls { get; set; } = new();
    public DateTime CreationTime { get; set; }
    public DateTime? LastEditedAt { get; set; }
    public string? OfficialReply { get; set; }
    public DateTime? RepliedAt { get; set; }
    public bool IsCurrentUserAuthor { get; set; }
    public bool HasCurrentUserReported { get; set; }
}

public class PublicHotelReviewsResultDto
{
    public PublicHotelReviewSummaryDto Summary { get; set; } = new();
    public long TotalCount { get; set; }
    public List<PublicHotelReviewItemDto> Items { get; set; } = new();
}
