using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Identity;
using BookingHotel.Rooms;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.MultiTenancy;

namespace BookingHotel.Reviews;

[RemoteService(IsEnabled = false)]
[AllowAnonymous]
public class PublicHotelReviewAppService : BookingHotelAppService, IPublicHotelReviewAppService
{
    private readonly IRepository<Review, Guid> _reviewRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<RoomType, Guid> _roomTypeRepository;
    private readonly IRepository<IdentityUser, Guid> _userRepository;
    private readonly ReviewDomainService _reviewDomainService;
    private readonly IRepository<ReviewReport, Guid>? _reviewReportRepository;

    public PublicHotelReviewAppService(
        IRepository<Review, Guid> reviewRepository,
        IRepository<Booking, Guid> bookingRepository,
        IRepository<RoomType, Guid> roomTypeRepository,
        IRepository<IdentityUser, Guid> userRepository,
        ReviewDomainService reviewDomainService,
        IRepository<ReviewReport, Guid>? reviewReportRepository = null)
    {
        _reviewRepository = reviewRepository;
        _bookingRepository = bookingRepository;
        _roomTypeRepository = roomTypeRepository;
        _userRepository = userRepository;
        _reviewDomainService = reviewDomainService;
        _reviewReportRepository = reviewReportRepository;
    }

    public async Task<PublicHotelReviewsResultDto> GetHotelReviewsAsync(Guid hotelId, GetPublicHotelReviewsInput input)
    {
        var maxResultCount = Math.Clamp(input.MaxResultCount <= 0 ? 6 : input.MaxResultCount, 1, 50);
        var skipCount = Math.Max(0, input.SkipCount);
        var currentUserId = CurrentUser.Id;

        using (DataFilter.Disable<IMultiTenant>())
        {
            var visibleReviews = await _reviewRepository.GetListAsync(r =>
                r.HotelId == hotelId && !r.IsHidden);

            var summaryComp = _reviewDomainService.BuildHotelSummary(visibleReviews);
            var summaryDto = new PublicHotelReviewSummaryDto
            {
                AverageOverallScore = summaryComp.AverageOverallScore,
                TotalCount = summaryComp.TotalCount,
                AverageCleanlinessScore = summaryComp.AverageCleanlinessScore,
                AverageStaffScore = summaryComp.AverageStaffScore,
                AverageAmenitiesScore = summaryComp.AverageAmenitiesScore,
                AverageLocationScore = summaryComp.AverageLocationScore,
                StarDistribution = summaryComp.StarDistribution
            };

            IEnumerable<Review> filtered = visibleReviews;
            if (input.RatingBucket.HasValue)
            {
                var bucket = Math.Clamp(input.RatingBucket.Value, 1, 5);
                filtered = filtered.Where(r => ReviewDomainService.ResolveStarBucket(r.OverallScore) == bucket);
            }

            filtered = input.SortBy switch
            {
                PublicReviewSortBy.HighestScore => filtered
                    .OrderByDescending(r => r.OverallScore)
                    .ThenByDescending(r => r.CreationTime),
                PublicReviewSortBy.LowestScore => filtered
                    .OrderBy(r => r.OverallScore)
                    .ThenByDescending(r => r.CreationTime),
                _ => filtered.OrderByDescending(r => r.CreationTime)
            };

            var filteredList = filtered.ToList();
            var paged = filteredList.Skip(skipCount).Take(maxResultCount).ToList();

            if (paged.Count == 0)
            {
                return new PublicHotelReviewsResultDto
                {
                    Summary = summaryDto,
                    TotalCount = filteredList.Count,
                    Items = new List<PublicHotelReviewItemDto>()
                };
            }

            var bookingIds = paged.Select(r => r.BookingId).Distinct().ToList();
            var bookings = (await _bookingRepository.GetListAsync(b => bookingIds.Contains(b.Id)))
                .ToDictionary(b => b.Id);

            var roomTypeIds = bookings.Values
                .Where(b => b.RoomTypeId.HasValue)
                .Select(b => b.RoomTypeId!.Value)
                .Distinct()
                .ToList();
            var roomTypes = roomTypeIds.Count > 0
                ? (await _roomTypeRepository.GetListAsync(rt => roomTypeIds.Contains(rt.Id)))
                    .ToDictionary(rt => rt.Id)
                : new Dictionary<Guid, RoomType>();

            var nonAnonGuestIds = paged
                .Where(r => !r.IsAnonymous)
                .Select(r => r.GuestId)
                .Distinct()
                .ToList();
            var users = nonAnonGuestIds.Count > 0
                ? (await _userRepository.GetListAsync(u => nonAnonGuestIds.Contains(u.Id)))
                    .ToDictionary(u => u.Id)
                : new Dictionary<Guid, IdentityUser>();

            var reportedReviewIds = new HashSet<Guid>();
            if (currentUserId.HasValue && _reviewReportRepository != null)
            {
                var pagedIds = paged.Select(r => r.Id).ToList();
                var userReports = await _reviewReportRepository.GetListAsync(rp =>
                    rp.ReporterUserId == currentUserId.Value && pagedIds.Contains(rp.ReviewId));
                foreach (var rp in userReports)
                {
                    reportedReviewIds.Add(rp.ReviewId);
                }
            }

            var items = paged.Select(r =>
            {
                bookings.TryGetValue(r.BookingId, out var booking);
                string? roomTypeName = null;
                if (booking?.RoomTypeId.HasValue == true && roomTypes.TryGetValue(booking.RoomTypeId.Value, out var rt))
                {
                    roomTypeName = rt.Name;
                }

                string displayName;
                string? avatarUrl = null;
                if (r.IsAnonymous)
                {
                    displayName = L["Reviews:AnonymousGuest"].Value;
                }
                else
                {
                    users.TryGetValue(r.GuestId, out var user);
                    var accountName = user != null
                        ? $"{user.Surname} {user.Name}".Trim()
                        : string.Empty;
                    displayName = !string.IsNullOrWhiteSpace(accountName)
                        ? accountName
                        : (!string.IsNullOrWhiteSpace(booking?.GuestFullName)
                            ? booking!.GuestFullName
                            : (user?.UserName ?? L["Reviews:AnonymousGuest"].Value));
                    avatarUrl = user?.GetProperty<string?>(BookingHotelIdentityConsts.AvatarUrlProperty);
                }

                return new PublicHotelReviewItemDto
                {
                    Id = r.Id,
                    GuestDisplayName = displayName,
                    IsAnonymous = r.IsAnonymous,
                    GuestAvatarUrl = avatarUrl,
                    RoomTypeName = roomTypeName,
                    StayCheckInDate = booking?.CheckInDate ?? r.CreationTime,
                    StayCheckOutDate = booking?.CheckOutDate ?? r.CreationTime,
                    CleanlinessScore = r.CleanlinessScore,
                    StaffScore = r.StaffScore,
                    AmenitiesScore = r.AmenitiesScore,
                    LocationScore = r.LocationScore,
                    OverallScore = r.OverallScore,
                    Comment = r.Comment,
                    PhotoUrls = r.GetPhotoUrls(),
                    CreationTime = r.CreationTime,
                    LastEditedAt = r.LastEditedAt,
                    OfficialReply = r.OfficialReply,
                    RepliedAt = r.RepliedAt,
                    IsCurrentUserAuthor = currentUserId.HasValue && r.GuestId == currentUserId.Value,
                    HasCurrentUserReported = reportedReviewIds.Contains(r.Id)
                };
            }).ToList();

            return new PublicHotelReviewsResultDto
            {
                Summary = summaryDto,
                TotalCount = filteredList.Count,
                Items = items
            };
        }
    }
}
