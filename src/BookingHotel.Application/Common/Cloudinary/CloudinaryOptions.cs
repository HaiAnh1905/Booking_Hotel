namespace BookingHotel.Common.Cloudinary;

public class CloudinaryOptions
{
    public const string SectionName = "Cloudinary";

    public string CloudName { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public string ApiSecret { get; set; } = string.Empty;

    public string Folder { get; set; } = "booking-hotel/hotels";
}

public class CloudinaryUploadResult
{
    public string Url { get; set; } = string.Empty;

    public string PublicId { get; set; } = string.Empty;
}
