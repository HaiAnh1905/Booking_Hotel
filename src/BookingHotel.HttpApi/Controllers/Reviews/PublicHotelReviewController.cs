using System;
using System.IO;
using System.Threading.Tasks;
using BookingHotel.Controllers;
using BookingHotel.Reviews;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;

namespace BookingHotel.HttpApi.Controllers.Reviews;

[RemoteService(Name = "PublicHotelReviews")]
[Area("app")]
[Route("api/app/public/hotels/{hotelId:guid}/reviews")]
[AllowAnonymous]
public class PublicHotelReviewController : BookingHotelController
{
    private readonly IPublicHotelReviewAppService _service;

    public PublicHotelReviewController(IPublicHotelReviewAppService service)
    {
        _service = service;
    }

    [HttpGet]
    public Task<PublicHotelReviewsResultDto> GetHotelReviewsAsync(Guid hotelId, [FromQuery] GetPublicHotelReviewsInput input)
    {
        return _service.GetHotelReviewsAsync(hotelId, input);
    }

    [HttpGet("/api/app/public/hotels/reviews/photos/{fileName}")]
    [AllowAnonymous]
    [ResponseCache(Duration = 86400, Location = ResponseCacheLocation.Any)]
    public IActionResult GetReviewPhoto(string fileName)
    {
        var safeFileName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(safeFileName) || safeFileName != fileName)
        {
            return NotFound();
        }

        var ext = Path.GetExtension(safeFileName).ToLowerInvariant();
        if (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".webp")
        {
            return NotFound();
        }

        var fullPath = Path.Combine(ReviewPhotoConsts.GetPhotosDirectoryPath(), safeFileName);
        if (!System.IO.File.Exists(fullPath))
        {
            return NotFound();
        }

        var contentType = ext switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg"
        };

        return PhysicalFile(fullPath, contentType);
    }
}
