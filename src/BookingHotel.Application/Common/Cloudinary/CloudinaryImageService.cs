using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp;
using Volo.Abp.DependencyInjection;

namespace BookingHotel.Common.Cloudinary;

public class CloudinaryImageService : ICloudinaryImageService, ITransientDependency
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".gif"
    };

    private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    private readonly CloudinaryOptions _options;
    private readonly ILogger<CloudinaryImageService> _logger;

    public CloudinaryImageService(
        IOptions<CloudinaryOptions> options,
        ILogger<CloudinaryImageService> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<CloudinaryUploadResult> UploadHotelImageAsync(Stream fileStream, string fileName, Guid hotelId)
    {
        EnsureConfigured();

        if (fileStream == null || !fileStream.CanRead)
        {
            throw new UserFriendlyException("Tệp ảnh không hợp lệ.");
        }

        var extension = Path.GetExtension(fileName ?? string.Empty);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedExtensions.Contains(extension))
        {
            throw new UserFriendlyException("Chỉ hỗ trợ định dạng ảnh JPG, JPEG, PNG, WEBP hoặc GIF.");
        }

        if (fileStream.CanSeek && fileStream.Length > MaxFileSizeBytes)
        {
            throw new UserFriendlyException("Dung lượng ảnh tối đa là 10MB.");
        }

        if (fileStream.CanSeek && fileStream.Length == 0)
        {
            throw new UserFriendlyException("Tệp ảnh rỗng.");
        }

        var cloudinary = CreateClient();
        var baseFolder = string.IsNullOrWhiteSpace(_options.Folder)
            ? "booking-hotel/hotels"
            : _options.Folder.Trim('/');

        var uploadParams = new ImageUploadParams
        {
            File = new FileDescription(fileName, fileStream),
            Folder = $"{baseFolder}/{hotelId:N}",
            UseFilename = false,
            UniqueFilename = true,
            Overwrite = false,
            Transformation = new Transformation().Width(1920).Crop("limit").Quality("auto:good")
        };

        var result = await cloudinary.UploadAsync(uploadParams);
        if (result.Error != null)
        {
            _logger.LogError("Cloudinary upload failed: {ErrorMessage}", result.Error.Message);
            throw new UserFriendlyException($"Tải ảnh lên Cloudinary thất bại: {result.Error.Message}");
        }

        var secureUrl = result.SecureUrl?.ToString() ?? result.Url?.ToString();
        if (string.IsNullOrWhiteSpace(secureUrl) || string.IsNullOrWhiteSpace(result.PublicId))
        {
            throw new UserFriendlyException("Cloudinary không trả về đường dẫn ảnh hợp lệ.");
        }

        return new CloudinaryUploadResult
        {
            Url = secureUrl,
            PublicId = result.PublicId
        };
    }

    public async Task DeleteImageAsync(string publicId)
    {
        if (string.IsNullOrWhiteSpace(publicId))
        {
            return;
        }

        if (!IsConfigured())
        {
            _logger.LogWarning("Cloudinary is not configured. Skipping remote delete for PublicId={PublicId}", publicId);
            return;
        }

        try
        {
            var cloudinary = CreateClient();
            var deleteParams = new DeletionParams(publicId)
            {
                ResourceType = ResourceType.Image
            };
            var result = await cloudinary.DestroyAsync(deleteParams);
            if (result.Error != null)
            {
                _logger.LogWarning("Cloudinary delete warning for {PublicId}: {Message}", publicId, result.Error.Message);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to delete image {PublicId} from Cloudinary.", publicId);
        }
    }

    private bool IsConfigured()
    {
        return !string.IsNullOrWhiteSpace(_options.CloudName)
            && !string.IsNullOrWhiteSpace(_options.ApiKey)
            && !string.IsNullOrWhiteSpace(_options.ApiSecret)
            && !_options.CloudName.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase);
    }

    private void EnsureConfigured()
    {
        if (!IsConfigured())
        {
            throw new UserFriendlyException(
                "Cloudinary chưa được cấu hình. Vui lòng cập nhật CloudName, ApiKey và ApiSecret trong tệp appsettings.secrets.json (hoặc biến môi trường).");
        }
    }

    private CloudinaryDotNet.Cloudinary CreateClient()
    {
        var account = new Account(_options.CloudName, _options.ApiKey, _options.ApiSecret);
        var client = new CloudinaryDotNet.Cloudinary(account);
        client.Api.Secure = true;
        return client;
    }
}
