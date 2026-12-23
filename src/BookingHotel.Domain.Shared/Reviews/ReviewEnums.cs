using System;
using System.IO;

namespace BookingHotel.Reviews;

public enum PublicReviewSortBy
{
    Newest = 0,
    HighestScore = 1,
    LowestScore = 2
}

public static class ReviewPhotoConsts
{
    public const int MaxPhotos = 5;
    public const long MaxPhotoSizeBytes = 5 * 1024 * 1024;
    public const string PhotoApiPrefix = "/api/app/public/hotels/reviews/photos/";

    public static string GetPhotosDirectoryPath()
    {
        return Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "review-photos");
    }
}
