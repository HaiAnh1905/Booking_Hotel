using System;
using System.IO;
using System.Threading.Tasks;

namespace BookingHotel.Common.Cloudinary;

public interface ICloudinaryImageService
{
    Task<CloudinaryUploadResult> UploadHotelImageAsync(Stream fileStream, string fileName, Guid hotelId);
    Task DeleteImageAsync(string publicId);
}
