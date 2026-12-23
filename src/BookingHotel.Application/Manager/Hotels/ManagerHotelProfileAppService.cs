using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Common.Cloudinary;
using BookingHotel.Frontdesk;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.Permissions;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Content;
using Volo.Abp.Data;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace BookingHotel.Manager.Hotels;

[Authorize]
public class ManagerHotelProfileAppService : ManagerAppServiceBase, IManagerHotelProfileAppService
{
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<HotelImage, Guid> _hotelImageRepository;
    private readonly ICloudinaryImageService _cloudinaryImageService;
    private readonly FrontdeskStayDomainService _stayDomainService;
    private readonly EarlyCheckInDomainService _earlyCheckInDomainService;
    private readonly CheckOutPolicyDomainService _checkOutPolicyDomainService;

    public ManagerHotelProfileAppService(
        IRepository<UserHotelAssignment, Guid> userHotelAssignmentRepository,
        IRepository<Hotel, Guid> hotelRepository,
        IRepository<HotelImage, Guid> hotelImageRepository,
        ICloudinaryImageService cloudinaryImageService,
        FrontdeskStayDomainService stayDomainService,
        EarlyCheckInDomainService earlyCheckInDomainService,
        CheckOutPolicyDomainService checkOutPolicyDomainService)
        : base(userHotelAssignmentRepository)
    {
        _hotelRepository = hotelRepository;
        _hotelImageRepository = hotelImageRepository;
        _cloudinaryImageService = cloudinaryImageService;
        _stayDomainService = stayDomainService;
        _earlyCheckInDomainService = earlyCheckInDomainService;
        _checkOutPolicyDomainService = checkOutPolicyDomainService;
    }

    public async Task<ManagerHotelProfileDto> GetAsync(Guid hotelId)
    {
        await CheckHotelManagerAccessAsync(hotelId);

        var hotel = await _hotelRepository.GetAsync(hotelId);
        var images = await GetOrderedHotelImagesAsync(hotelId);

        return MapProfileDto(hotel, images);
    }

    [Authorize(BookingHotelPermissions.Hotels.Default)]
    public async Task<ManagerHotelProfileDto> UpdateAsync(UpdateManagerHotelProfileDto input)
    {
        await CheckHotelManagerAccessAsync(input.HotelId);

        var hotel = await _hotelRepository.GetAsync(input.HotelId);

        // Bảo vệ bất biến: HotelCode, TenantId và Tên khách sạn không được phép thay đổi bởi Hotel Manager
        hotel.Address = input.Address;
        hotel.City = input.City;
        hotel.Phone = input.Phone;
        hotel.Email = input.Email;
        hotel.StandardCheckInTime = input.StandardCheckInTime;
        hotel.StandardCheckOutTime = input.StandardCheckOutTime;
        if (input.TurnoverBufferMinutes.HasValue)
        {
            _stayDomainService.ValidateTurnoverBuffer(
                input.TurnoverBufferMinutes.Value,
                input.StandardCheckInTime,
                input.StandardCheckOutTime,
                input.ConfirmExceedStandardGap);
            hotel.TurnoverBufferMinutes = input.TurnoverBufferMinutes.Value;
        }

        // RM-019: Validate & persist multi-tier Early Check-in policy atomically with StandardCheckInTime
        var hasExplicitPolicyUpdate =
            input.AllowEarlyCheckIn.HasValue ||
            input.EarliestAllowedCheckInTime.HasValue ||
            input.EarlyCheckInTiers != null;

        if (hasExplicitPolicyUpdate)
        {
            var allowEarly = input.AllowEarlyCheckIn ?? hotel.AllowEarlyCheckIn;
            var earliestTime = input.EarliestAllowedCheckInTime ?? hotel.EarliestAllowedCheckInTime;
            var parsedTiers = new List<EarlyCheckInFeeTier>();

            if (input.EarlyCheckInTiers != null)
            {
                foreach (var tierDto in input.EarlyCheckInTiers)
                {
                    if (!EarlyCheckInDomainService.TryParseTime(tierDto.FromTime, out var fromTime) ||
                        !EarlyCheckInDomainService.TryParseTime(tierDto.ToTime, out var toTime))
                    {
                        throw new BusinessException("BookingHotel:EarlyCheckInTiersContiguityInvalid")
                            .WithData("EarliestAllowedTime", EarlyCheckInDomainService.FormatHm(earliestTime))
                            .WithData("StandardCheckInTime", EarlyCheckInDomainService.FormatHm(input.StandardCheckInTime));
                    }

                    parsedTiers.Add(new EarlyCheckInFeeTier(fromTime, toTime, tierDto.FeeType, tierDto.FeeValue));
                }
            }
            else if (allowEarly)
            {
                parsedTiers.AddRange(_earlyCheckInDomainService.ResolveEffectivePolicy(hotel).Tiers);
            }

            var validated = _earlyCheckInDomainService.ValidateAndNormalizePolicy(
                allowEarly,
                earliestTime,
                input.StandardCheckInTime,
                parsedTiers);

            hotel.AllowEarlyCheckIn = validated.AllowEarlyCheckIn;
            hotel.EarliestAllowedCheckInTime = validated.EarliestAllowedCheckInTime;
            hotel.EarlyCheckInTiersJson = validated.SerializedTiersJson;
        }
        else if (hotel.AllowEarlyCheckIn)
        {
            // Keep existing tiers aligned when a legacy caller only updates StandardCheckInTime
            var existingPolicy = _earlyCheckInDomainService.ResolveEffectivePolicy(hotel);
            var existingTiers = existingPolicy.Tiers.ToList();
            if (existingTiers.Count > 0 && existingTiers[^1].FromTime < input.StandardCheckInTime && existingPolicy.EarliestAllowedCheckInTime < input.StandardCheckInTime)
            {
                existingTiers[^1] = existingTiers[^1] with { ToTime = input.StandardCheckInTime };
                var normalized = _earlyCheckInDomainService.ValidateAndNormalizePolicy(
                    true,
                    existingPolicy.EarliestAllowedCheckInTime,
                    input.StandardCheckInTime,
                    existingTiers);
                hotel.EarlyCheckInTiersJson = normalized.SerializedTiersJson;
            }
            else
            {
                var fallback = EarlyCheckInDomainService.BuildDefaultPolicy(input.StandardCheckInTime);
                hotel.AllowEarlyCheckIn = fallback.AllowEarlyCheckIn;
                hotel.EarliestAllowedCheckInTime = fallback.EarliestAllowedCheckInTime;
                hotel.EarlyCheckInTiersJson = EarlyCheckInDomainService.SerializeTiers(fallback.Tiers);
            }
        }

        if (input.AutoNoShowEnabled.HasValue)
        {
            hotel.AutoNoShowEnabled = input.AutoNoShowEnabled.Value;
        }
        if (input.NoShowCutoffTime.HasValue)
        {
            hotel.NoShowCutoffTime = input.NoShowCutoffTime.Value;
        }
        if (input.NoShowCutoffNextDay.HasValue)
        {
            hotel.NoShowCutoffNextDay = input.NoShowCutoffNextDay.Value;
        }

        hotel.SetProperty("Description", input.Description);
        hotel.SetProperty("AmenitiesJson", input.AmenitiesJson);
        hotel.SetProperty("HouseRules", input.HouseRules);

        await _hotelRepository.UpdateAsync(hotel);

        var images = await GetOrderedHotelImagesAsync(hotel.Id);
        return MapProfileDto(hotel, images);
    }

    [Authorize(BookingHotelPermissions.Hotels.Default)]
    public async Task<HotelImageDto> UploadImageAsync(
        Guid hotelId,
        IRemoteStreamContent file,
        string? caption = null,
        bool isPrimary = false)
    {
        await CheckHotelManagerAccessAsync(hotelId);
        var hotel = await _hotelRepository.GetAsync(hotelId);

        if (file == null)
        {
            throw new UserFriendlyException("Vui lòng chọn tệp ảnh để tải lên.");
        }

        await using var stream = file.GetStream();
        var uploadResult = await _cloudinaryImageService.UploadHotelImageAsync(
            stream,
            file.FileName ?? "hotel-image.jpg",
            hotelId);

        var existingImages = await _hotelImageRepository.GetListAsync(x => x.HotelId == hotelId);
        var shouldBePrimary = isPrimary || existingImages.Count == 0;

        if (shouldBePrimary && existingImages.Count > 0)
        {
            foreach (var img in existingImages.Where(x => x.IsPrimary))
            {
                img.IsPrimary = false;
                await _hotelImageRepository.UpdateAsync(img);
            }
        }

        var nextSortOrder = existingImages.Count > 0
            ? existingImages.Max(x => x.SortOrder) + 1
            : 0;

        var newImage = new HotelImage(
            GuidGenerator.Create(),
            hotelId,
            uploadResult.Url,
            uploadResult.PublicId,
            string.IsNullOrWhiteSpace(caption) ? null : caption.Trim(),
            shouldBePrimary,
            nextSortOrder,
            hotel.TenantId);

        await _hotelImageRepository.InsertAsync(newImage, autoSave: true);

        return MapImageDto(newImage);
    }

    [Authorize(BookingHotelPermissions.Hotels.Default)]
    public async Task<HotelImageDto> UpdateImageAsync(Guid hotelId, Guid imageId, UpdateHotelImageDto input)
    {
        await CheckHotelManagerAccessAsync(hotelId);

        var image = await _hotelImageRepository.FirstOrDefaultAsync(x => x.Id == imageId && x.HotelId == hotelId);
        if (image == null)
        {
            throw new EntityNotFoundException(typeof(HotelImage), imageId);
        }

        image.Caption = string.IsNullOrWhiteSpace(input.Caption) ? null : input.Caption.Trim();
        image.SortOrder = input.SortOrder;

        if (input.IsPrimary && !image.IsPrimary)
        {
            var otherPrimaries = await _hotelImageRepository.GetListAsync(x =>
                x.HotelId == hotelId && x.Id != imageId && x.IsPrimary);
            foreach (var other in otherPrimaries)
            {
                other.IsPrimary = false;
                await _hotelImageRepository.UpdateAsync(other);
            }

            image.IsPrimary = true;
        }
        else if (!input.IsPrimary && image.IsPrimary)
        {
            var otherImages = await _hotelImageRepository.GetListAsync(x => x.HotelId == hotelId && x.Id != imageId);
            if (otherImages.Count > 0)
            {
                image.IsPrimary = false;
                var replacement = otherImages
                    .OrderBy(x => x.SortOrder)
                    .ThenBy(x => x.CreationTime)
                    .First();
                replacement.IsPrimary = true;
                await _hotelImageRepository.UpdateAsync(replacement);
            }
        }

        await _hotelImageRepository.UpdateAsync(image, autoSave: true);

        return MapImageDto(image);
    }

    [Authorize(BookingHotelPermissions.Hotels.Default)]
    public async Task<HotelImageDto> ReplaceImageAsync(
        Guid hotelId,
        Guid imageId,
        IRemoteStreamContent file,
        string? caption = null,
        bool? isPrimary = null)
    {
        await CheckHotelManagerAccessAsync(hotelId);

        var image = await _hotelImageRepository.FirstOrDefaultAsync(x => x.Id == imageId && x.HotelId == hotelId);
        if (image == null)
        {
            throw new EntityNotFoundException(typeof(HotelImage), imageId);
        }

        if (file == null)
        {
            throw new UserFriendlyException("Vui lòng chọn tệp ảnh mới.");
        }

        var oldPublicId = image.PublicId;

        await using var stream = file.GetStream();
        var uploadResult = await _cloudinaryImageService.UploadHotelImageAsync(
            stream,
            file.FileName ?? "hotel-image.jpg",
            hotelId);

        image.Url = uploadResult.Url;
        image.PublicId = uploadResult.PublicId;

        if (caption != null)
        {
            image.Caption = string.IsNullOrWhiteSpace(caption) ? null : caption.Trim();
        }

        if (isPrimary == true && !image.IsPrimary)
        {
            var otherPrimaries = await _hotelImageRepository.GetListAsync(x =>
                x.HotelId == hotelId && x.Id != imageId && x.IsPrimary);
            foreach (var other in otherPrimaries)
            {
                other.IsPrimary = false;
                await _hotelImageRepository.UpdateAsync(other);
            }

            image.IsPrimary = true;
        }

        await _hotelImageRepository.UpdateAsync(image, autoSave: true);

        if (!string.IsNullOrWhiteSpace(oldPublicId))
        {
            await _cloudinaryImageService.DeleteImageAsync(oldPublicId);
        }

        return MapImageDto(image);
    }

    [Authorize(BookingHotelPermissions.Hotels.Default)]
    public async Task DeleteImageAsync(Guid hotelId, Guid imageId)
    {
        await CheckHotelManagerAccessAsync(hotelId);

        var image = await _hotelImageRepository.FirstOrDefaultAsync(x => x.Id == imageId && x.HotelId == hotelId);
        if (image == null)
        {
            throw new EntityNotFoundException(typeof(HotelImage), imageId);
        }

        var wasPrimary = image.IsPrimary;
        var publicId = image.PublicId;

        await _hotelImageRepository.DeleteAsync(image, autoSave: true);

        if (wasPrimary)
        {
            var remaining = await _hotelImageRepository.GetListAsync(x => x.HotelId == hotelId);
            var nextPrimary = remaining
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.CreationTime)
                .FirstOrDefault();
            if (nextPrimary != null)
            {
                nextPrimary.IsPrimary = true;
                await _hotelImageRepository.UpdateAsync(nextPrimary, autoSave: true);
            }
        }

        if (!string.IsNullOrWhiteSpace(publicId))
        {
            await _cloudinaryImageService.DeleteImageAsync(publicId);
        }
    }

    [Authorize(BookingHotelPermissions.Hotels.Default)]
    public async Task<List<HotelImageDto>> ReorderImagesAsync(ReorderHotelImagesDto input)
    {
        await CheckHotelManagerAccessAsync(input.HotelId);

        var images = await _hotelImageRepository.GetListAsync(x => x.HotelId == input.HotelId);
        var imageMap = images.ToDictionary(x => x.Id);

        var order = 0;
        foreach (var id in input.ImageIds.Distinct())
        {
            if (imageMap.TryGetValue(id, out var img))
            {
                img.SortOrder = order++;
                await _hotelImageRepository.UpdateAsync(img);
            }
        }

        foreach (var remaining in images.Where(x => !input.ImageIds.Contains(x.Id)).OrderBy(x => x.SortOrder))
        {
            remaining.SortOrder = order++;
            await _hotelImageRepository.UpdateAsync(remaining);
        }

        return images
            .OrderByDescending(x => x.IsPrimary)
            .ThenBy(x => x.SortOrder)
            .ThenBy(x => x.CreationTime)
            .Select(MapImageDto)
            .ToList();
    }

    private async Task<List<HotelImageDto>> GetOrderedHotelImagesAsync(Guid hotelId)
    {
        var images = await _hotelImageRepository.GetListAsync(x => x.HotelId == hotelId);
        return images
            .OrderByDescending(x => x.IsPrimary)
            .ThenBy(x => x.SortOrder)
            .ThenBy(x => x.CreationTime)
            .Select(MapImageDto)
            .ToList();
    }

    private ManagerHotelProfileDto MapProfileDto(Hotel hotel, List<HotelImageDto> images)
    {
        var effectivePolicy = _earlyCheckInDomainService.ResolveEffectivePolicy(hotel);
        return new ManagerHotelProfileDto
        {
            Id = hotel.Id,
            Name = hotel.Name,
            Code = hotel.Code,
            Address = hotel.Address,
            City = hotel.City,
            Phone = hotel.Phone,
            Email = hotel.Email,
            StarRating = hotel.StarRating,
            RoomCount = hotel.RoomCount,
            ManagerName = hotel.ManagerName,
            StandardCheckInTime = hotel.StandardCheckInTime,
            StandardCheckOutTime = hotel.StandardCheckOutTime,
            TurnoverBufferMinutes = hotel.TurnoverBufferMinutes,
            AllowEarlyCheckIn = effectivePolicy.AllowEarlyCheckIn,
            EarliestAllowedCheckInTime = effectivePolicy.EarliestAllowedCheckInTime,
            EarlyCheckInTiers = effectivePolicy.Tiers.Select(t => new EarlyCheckInFeeTierDto
            {
                FromTime = EarlyCheckInDomainService.FormatHm(t.FromTime),
                ToTime = EarlyCheckInDomainService.FormatHm(t.ToTime),
                FeeType = t.FeeType,
                FeeValue = t.FeeValue
            }).ToList(),
            AutoNoShowEnabled = hotel.AutoNoShowEnabled,
            NoShowCutoffTime = hotel.NoShowCutoffTime,
            NoShowCutoffNextDay = hotel.NoShowCutoffNextDay,
            Description = hotel.GetProperty<string>("Description"),
            AmenitiesJson = hotel.GetProperty<string>("AmenitiesJson"),
            HouseRules = hotel.GetProperty<string>("HouseRules"),
            Images = images
        };
    }

    public async Task<HotelCheckOutPolicyDto> GetCheckOutPolicyAsync(Guid hotelId)
    {
        await CheckHotelManagerAccessAsync(hotelId);
        var hotel = await _hotelRepository.GetAsync(hotelId);
        return MapCheckOutPolicyDto(hotel);
    }

    [Authorize(BookingHotelPermissions.Hotels.Default)]
    public async Task<HotelCheckOutPolicyDto> UpdateCheckOutPolicyAsync(Guid hotelId, UpdateHotelCheckOutPolicyDto input)
    {
        await CheckHotelManagerAccessAsync(hotelId);
        var hotel = await _hotelRepository.GetAsync(hotelId);

        if (!CheckOutPolicyDomainService.TryParseTime(input.LatestAllowedCheckOutTime, out var latestTime))
        {
            throw new BusinessException("BookingHotel:InvalidLatestAllowedCheckOutTime");
        }

        var parsedTiers = new List<LateCheckOutFeeTier>();
        if (input.LateCheckOutTiers != null)
        {
            foreach (var tierDto in input.LateCheckOutTiers)
            {
                if (!CheckOutPolicyDomainService.TryParseTime(tierDto.FromTime, out var fromTime) ||
                    !CheckOutPolicyDomainService.TryParseTime(tierDto.ToTime, out var toTime))
                {
                    throw new BusinessException("BookingHotel:LateCheckOutTierInvalidRange");
                }

                parsedTiers.Add(new LateCheckOutFeeTier(
                    fromTime,
                    toTime,
                    tierDto.FeeType,
                    tierDto.FeeType == LateCheckOutFeeType.Free ? 0m : tierDto.FeeValue));
            }
        }

        var policy = new HotelCheckOutPolicy(
            StandardCheckOutTime: hotel.StandardCheckOutTime,
            CheckOutGraceMinutes: input.CheckOutGraceMinutes,
            CheckOutAlertLeadMinutes: input.CheckOutAlertLeadMinutes,
            AllowLateCheckOut: input.AllowLateCheckOut,
            LatestAllowedCheckOutTime: latestTime,
            LateCheckOutTiers: parsedTiers,
            EarlyCheckOutPenaltyType: input.EarlyCheckOutPenaltyType,
            EarlyCheckOutPenaltyValue: input.EarlyCheckOutPenaltyType == EarlyCheckOutPenaltyType.PercentageOfUnusedNights
                ? input.EarlyCheckOutPenaltyValue
                : 0m);

        _checkOutPolicyDomainService.ValidatePolicy(policy);

        hotel.CheckOutGraceMinutes = policy.CheckOutGraceMinutes;
        hotel.CheckOutAlertLeadMinutes = policy.CheckOutAlertLeadMinutes;
        hotel.AllowLateCheckOut = policy.AllowLateCheckOut;
        hotel.LatestAllowedCheckOutTime = policy.LatestAllowedCheckOutTime;
        hotel.LateCheckOutTiersJson = CheckOutPolicyDomainService.SerializeTiers(policy.LateCheckOutTiers);
        hotel.EarlyCheckOutPenaltyType = policy.EarlyCheckOutPenaltyType;
        hotel.EarlyCheckOutPenaltyValue = policy.EarlyCheckOutPenaltyValue;

        await _hotelRepository.UpdateAsync(hotel, autoSave: true);
        return MapCheckOutPolicyDto(hotel);
    }

    private static HotelCheckOutPolicyDto MapCheckOutPolicyDto(Hotel hotel)
    {
        var effective = CheckOutPolicyDomainService.ResolveHotelPolicy(hotel);
        return new HotelCheckOutPolicyDto
        {
            HotelId = hotel.Id,
            StandardCheckOutTime = CheckOutPolicyDomainService.FormatHm(effective.StandardCheckOutTime),
            CheckOutGraceMinutes = effective.CheckOutGraceMinutes,
            CheckOutAlertLeadMinutes = effective.CheckOutAlertLeadMinutes,
            AllowLateCheckOut = effective.AllowLateCheckOut,
            LatestAllowedCheckOutTime = CheckOutPolicyDomainService.FormatHm(effective.LatestAllowedCheckOutTime),
            LateCheckOutTiers = effective.LateCheckOutTiers.Select(t => new LateCheckOutFeeTierDto
            {
                FromTime = CheckOutPolicyDomainService.FormatHm(t.FromTime),
                ToTime = CheckOutPolicyDomainService.FormatHm(t.ToTime),
                FeeType = t.FeeType,
                FeeValue = t.FeeValue
            }).ToList(),
            EarlyCheckOutPenaltyType = effective.EarlyCheckOutPenaltyType,
            EarlyCheckOutPenaltyValue = effective.EarlyCheckOutPenaltyValue
        };
    }

    private static HotelImageDto MapImageDto(HotelImage image)
    {
        return new HotelImageDto
        {
            Id = image.Id,
            HotelId = image.HotelId,
            Url = image.Url,
            PublicId = image.PublicId,
            Caption = image.Caption,
            IsPrimary = image.IsPrimary,
            SortOrder = image.SortOrder
        };
    }
}
