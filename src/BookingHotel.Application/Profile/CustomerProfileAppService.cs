using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using BookingHotel.Auth;
using BookingHotel.Bookings;
using BookingHotel.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Volo.Abp;
using Volo.Abp.Caching;
using Volo.Abp.Content;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Emailing;
using Volo.Abp.Identity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Users;

namespace BookingHotel.Profile;

[RemoteService(IsEnabled = false)]
[Authorize]
public class CustomerProfileAppService : BookingHotelAppService, ICustomerProfileAppService
{
    public const int OtpExpiryMinutes = 10;
    public const int OtpCooldownSeconds = 60;
    public const int MaxOtpAttempts = 5;
    public const long MaxAvatarSizeBytes = 2 * 1024 * 1024; // 2 MB
    public const int ProfileUpdateCooldownDays = 30;
    public const int PasswordChangeCooldownDays = 30;

    private static readonly Regex PhoneRegex = new(@"^\+?[0-9]{8,15}$", RegexOptions.Compiled);
    private static readonly HashSet<string> AllowedAvatarMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/jpg",
        "image/png",
        "image/webp"
    };

    private readonly IdentityUserManager _userManager;
    private readonly IRepository<IdentityUser, Guid> _userRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IUserRefreshTokenRepository _refreshTokenRepository;
    private readonly RefreshTokenDomainService _refreshTokenDomainService;
    private readonly IRefreshTokenCookieService _refreshTokenCookieService;
    private readonly IDistributedCache<ProfileVerificationOtpCacheItem> _otpCache;
    private readonly IEmailSender _emailSender;
    private readonly IPhoneOtpSender _phoneOtpSender;
    private readonly IGoogleTokenValidator _googleTokenValidator;

    public CustomerProfileAppService(
        IdentityUserManager userManager,
        IRepository<IdentityUser, Guid> userRepository,
        IRepository<Booking, Guid> bookingRepository,
        IUserRefreshTokenRepository refreshTokenRepository,
        RefreshTokenDomainService refreshTokenDomainService,
        IRefreshTokenCookieService refreshTokenCookieService,
        IDistributedCache<ProfileVerificationOtpCacheItem> otpCache,
        IEmailSender emailSender,
        IPhoneOtpSender phoneOtpSender,
        IGoogleTokenValidator googleTokenValidator)
    {
        _userManager = userManager;
        _userRepository = userRepository;
        _bookingRepository = bookingRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _refreshTokenDomainService = refreshTokenDomainService;
        _refreshTokenCookieService = refreshTokenCookieService;
        _otpCache = otpCache;
        _emailSender = emailSender;
        _phoneOtpSender = phoneOtpSender;
        _googleTokenValidator = googleTokenValidator;
    }

    public async Task<CustomerProfileDto> GetAsync()
    {
        var user = await GetCurrentUserEntityAsync();
        return await MapProfileDtoAsync(user);
    }

    public async Task<CustomerProfileDto> UpdateAsync(UpdateCustomerProfileDto input)
    {
        var user = await GetCurrentUserEntityAsync();

        var nowUtc = DateTime.UtcNow;
        var lastProfileUpdatedUtc = ParseUtcTimestamp(
            user.GetProperty<string?>(BookingHotelIdentityConsts.LastProfileUpdatedAtUtcProperty));
        if (lastProfileUpdatedUtc.HasValue)
        {
            var nextAllowedUtc = lastProfileUpdatedUtc.Value.AddDays(ProfileUpdateCooldownDays);
            if (nowUtc < nextAllowedUtc)
            {
                var remainingDays = Math.Max(1, (int)Math.Ceiling((nextAllowedUtc - nowUtc).TotalDays));
                throw new UserFriendlyException(L[
                    "Profile:ProfileUpdateCooldownActive",
                    remainingDays,
                    nextAllowedUtc.ToLocalTime().ToString("dd/MM/yyyy")]);
            }
        }

        var firstName = input.FirstName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(firstName))
        {
            throw new UserFriendlyException(L["Profile:FirstNameRequired"]);
        }

        var lastName = string.IsNullOrWhiteSpace(input.LastName) ? null : input.LastName.Trim();

        string? normalizedDob = null;
        if (!string.IsNullOrWhiteSpace(input.DateOfBirth))
        {
            var rawDob = input.DateOfBirth.Trim();
            var datePart = rawDob.Contains('T') ? rawDob.Split('T')[0] : rawDob;
            if (!DateTime.TryParseExact(
                datePart,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var dob))
            {
                throw new UserFriendlyException(L["Profile:InvalidDateOfBirth"]);
            }

            var today = Clock.Now.Date;
            if (dob > today || dob < today.AddYears(-120))
            {
                throw new UserFriendlyException(L["Profile:InvalidDateOfBirth"]);
            }
            if (dob > today.AddYears(-18))
            {
                throw new UserFriendlyException(L["Profile:MinimumAgeRequired", 18]);
            }

            normalizedDob = dob.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        string? normalizedGender = null;
        if (!string.IsNullOrWhiteSpace(input.Gender))
        {
            var matched = CustomerGenderValues.All.FirstOrDefault(g =>
                string.Equals(g, input.Gender.Trim(), StringComparison.OrdinalIgnoreCase));
            if (matched == null)
            {
                throw new UserFriendlyException(L["Profile:InvalidGender"]);
            }

            normalizedGender = matched;
        }

        var nationality = string.IsNullOrWhiteSpace(input.Nationality) ? null : input.Nationality.Trim();
        var address = string.IsNullOrWhiteSpace(input.Address) ? null : input.Address.Trim();

        user.Name = firstName;
        user.Surname = lastName;
        user.SetProperty(BookingHotelIdentityConsts.DateOfBirthProperty, normalizedDob);
        user.SetProperty(BookingHotelIdentityConsts.GenderProperty, normalizedGender);
        user.SetProperty(BookingHotelIdentityConsts.NationalityProperty, nationality);
        user.SetProperty(BookingHotelIdentityConsts.AddressProperty, address);
        user.SetProperty(BookingHotelIdentityConsts.LastProfileUpdatedAtUtcProperty, nowUtc.ToString("O"));

        var updateResult = await _userManager.UpdateAsync(user);
        EnsureIdentitySucceeded(updateResult);

        return await MapProfileDtoAsync(user);
    }

    public async Task<UploadAvatarResultDto> UploadAvatarAsync(IRemoteStreamContent file)
    {
        if (file == null)
        {
            throw new UserFriendlyException(L["Profile:AvatarFileRequired"]);
        }

        var contentType = file.ContentType?.Trim() ?? string.Empty;
        if (!AllowedAvatarMimeTypes.Contains(contentType))
        {
            throw new UserFriendlyException(L["Profile:AvatarInvalidFormat"]);
        }

        if (file.ContentLength.HasValue && file.ContentLength.Value > MaxAvatarSizeBytes)
        {
            throw new UserFriendlyException(L["Profile:AvatarTooLarge"]);
        }

        await using var ms = new MemoryStream();
        await file.GetStream().CopyToAsync(ms);
        var bytes = ms.ToArray();

        if (bytes.Length == 0)
        {
            throw new UserFriendlyException(L["Profile:AvatarFileRequired"]);
        }
        if (bytes.Length > MaxAvatarSizeBytes)
        {
            throw new UserFriendlyException(L["Profile:AvatarTooLarge"]);
        }

        var ext = DetectSafeImageExtension(bytes);
        if (ext == null)
        {
            throw new UserFriendlyException(L["Profile:AvatarInvalidFormat"]);
        }

        var user = await GetCurrentUserEntityAsync();
        var avatarsDir = CustomerAvatarConsts.GetAvatarsDirectoryPath();
        Directory.CreateDirectory(avatarsDir);

        var fileName = $"{user.Id:N}_{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(avatarsDir, fileName);
        await File.WriteAllBytesAsync(fullPath, bytes);

        var oldAvatarUrl = user.GetProperty<string?>(BookingHotelIdentityConsts.AvatarUrlProperty);
        TryDeleteLocalAvatarFile(oldAvatarUrl);

        var newAvatarUrl = $"{CustomerAvatarConsts.AvatarApiPrefix}{fileName}";
        user.SetProperty(BookingHotelIdentityConsts.AvatarUrlProperty, newAvatarUrl);
        var updateResult = await _userManager.UpdateAsync(user);
        EnsureIdentitySucceeded(updateResult);

        return new UploadAvatarResultDto { AvatarUrl = newAvatarUrl };
    }

    public async Task DeleteAvatarAsync()
    {
        var user = await GetCurrentUserEntityAsync();
        var oldAvatarUrl = user.GetProperty<string?>(BookingHotelIdentityConsts.AvatarUrlProperty);
        TryDeleteLocalAvatarFile(oldAvatarUrl);

        user.SetProperty(BookingHotelIdentityConsts.AvatarUrlProperty, null);
        var updateResult = await _userManager.UpdateAsync(user);
        EnsureIdentitySucceeded(updateResult);
    }

    public async Task<RequestOtpResultDto> RequestEmailChangeAsync(RequestEmailChangeDto input)
    {
        var user = await GetCurrentUserEntityAsync();
        var newEmail = (input.NewEmail ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(newEmail) || !newEmail.Contains('@'))
        {
            throw new UserFriendlyException(L["Profile:EmailInvalid"]);
        }

        if (user.EmailConfirmed &&
            string.Equals(newEmail, user.Email, StringComparison.OrdinalIgnoreCase))
        {
            throw new UserFriendlyException(L["Profile:EmailSameAsCurrent"]);
        }

        await EnsureEmailIsUniqueAsync(newEmail, user.Id);

        var cacheKey = BuildOtpCacheKey(user.Id, "email");
        var nowUtc = DateTime.UtcNow;
        var existing = await _otpCache.GetAsync(cacheKey);
        if (existing != null && (nowUtc - existing.LastSentAtUtc).TotalSeconds < OtpCooldownSeconds)
        {
            var waitSeconds = (int)Math.Ceiling(OtpCooldownSeconds - (nowUtc - existing.LastSentAtUtc).TotalSeconds);
            throw new UserFriendlyException(L["Profile:OtpCooldownActive", waitSeconds]);
        }

        var otpCode = GenerateSixDigitOtp();
        var normalizedTarget = newEmail.ToUpperInvariant();
        var item = new ProfileVerificationOtpCacheItem
        {
            UserId = user.Id,
            Channel = "Email",
            TargetValue = normalizedTarget,
            OtpHash = ComputeOtpHash(user.Id, "Email", normalizedTarget, otpCode),
            ExpiresAtUtc = nowUtc.AddMinutes(OtpExpiryMinutes),
            LastSentAtUtc = nowUtc,
            AttemptCount = 0
        };

        await _otpCache.SetAsync(cacheKey, item, new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(OtpExpiryMinutes)
        });

        await SendEmailChangeOtpAsync(newEmail, otpCode, BuildFullName(user));

        return new RequestOtpResultDto
        {
            ExpiresInSeconds = OtpExpiryMinutes * 60,
            CooldownSeconds = OtpCooldownSeconds,
            DeliveryChannel = "Email",
            MaskedDestination = FallbackPhoneOtpSender.MaskEmail(newEmail)
        };
    }

    public async Task<CustomerProfileDto> ConfirmEmailChangeAsync(ConfirmEmailChangeDto input)
    {
        var user = await GetCurrentUserEntityAsync();
        var newEmail = (input.NewEmail ?? string.Empty).Trim();
        var otpCode = (input.OtpCode ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(newEmail) || string.IsNullOrWhiteSpace(otpCode))
        {
            throw new UserFriendlyException(L["Profile:OtpInvalid"]);
        }

        var cacheKey = BuildOtpCacheKey(user.Id, "email");
        var normalizedTarget = newEmail.ToUpperInvariant();
        await VerifyAndConsumeOtpAsync(cacheKey, user.Id, "Email", normalizedTarget, otpCode);

        await EnsureEmailIsUniqueAsync(newEmail, user.Id);

        var oldEmail = user.Email;
        if (!string.IsNullOrWhiteSpace(oldEmail) &&
            string.Equals(newEmail, oldEmail, StringComparison.OrdinalIgnoreCase))
        {
            if (!user.EmailConfirmed)
            {
                var confirmToken = await _userManager.GenerateEmailConfirmationTokenAsync(user);
                var confirmResult = await _userManager.ConfirmEmailAsync(user, confirmToken);
                EnsureIdentitySucceeded(confirmResult);
            }
        }
        else
        {
            var changeEmailToken = await _userManager.GenerateChangeEmailTokenAsync(user, newEmail);
            var emailResult = await _userManager.ChangeEmailAsync(user, newEmail, changeEmailToken);
            EnsureIdentitySucceeded(emailResult);

            // Q2: Đồng bộ cập nhật UserName theo Email mới khi tài khoản dùng email làm tên đăng nhập
            if (!string.IsNullOrWhiteSpace(oldEmail) &&
                string.Equals(user.UserName, oldEmail, StringComparison.OrdinalIgnoreCase))
            {
                var userNameResult = await _userManager.SetUserNameAsync(user, newEmail);
                EnsureIdentitySucceeded(userNameResult);
            }
        }

        return await MapProfileDtoAsync(user);
    }

    public async Task<RequestOtpResultDto> RequestPhoneChangeAsync(RequestPhoneChangeDto input)
    {
        var user = await GetCurrentUserEntityAsync();
        var normalizedPhone = NormalizePhone(input.NewPhoneNumber);
        if (string.IsNullOrWhiteSpace(normalizedPhone) || !PhoneRegex.IsMatch(normalizedPhone))
        {
            throw new UserFriendlyException(L["Profile:PhoneInvalid"]);
        }

        if (user.PhoneNumberConfirmed &&
            string.Equals(NormalizePhone(user.PhoneNumber), normalizedPhone, StringComparison.Ordinal))
        {
            throw new UserFriendlyException(L["Profile:PhoneSameAsCurrent"]);
        }

        var cacheKey = BuildOtpCacheKey(user.Id, "phone");
        var nowUtc = DateTime.UtcNow;
        var existing = await _otpCache.GetAsync(cacheKey);
        if (existing != null && (nowUtc - existing.LastSentAtUtc).TotalSeconds < OtpCooldownSeconds)
        {
            var waitSeconds = (int)Math.Ceiling(OtpCooldownSeconds - (nowUtc - existing.LastSentAtUtc).TotalSeconds);
            throw new UserFriendlyException(L["Profile:OtpCooldownActive", waitSeconds]);
        }

        var otpCode = GenerateSixDigitOtp();
        var item = new ProfileVerificationOtpCacheItem
        {
            UserId = user.Id,
            Channel = "Phone",
            TargetValue = normalizedPhone,
            OtpHash = ComputeOtpHash(user.Id, "Phone", normalizedPhone, otpCode),
            ExpiresAtUtc = nowUtc.AddMinutes(OtpExpiryMinutes),
            LastSentAtUtc = nowUtc,
            AttemptCount = 0
        };

        await _otpCache.SetAsync(cacheKey, item, new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(OtpExpiryMinutes)
        });

        var delivery = await _phoneOtpSender.SendAsync(
            normalizedPhone,
            otpCode,
            user.Email,
            BuildFullName(user));

        return new RequestOtpResultDto
        {
            ExpiresInSeconds = OtpExpiryMinutes * 60,
            CooldownSeconds = OtpCooldownSeconds,
            DeliveryChannel = delivery.DeliveryChannel,
            MaskedDestination = delivery.MaskedDestination
        };
    }

    public async Task<CustomerProfileDto> ConfirmPhoneChangeAsync(ConfirmPhoneChangeDto input)
    {
        var user = await GetCurrentUserEntityAsync();
        var normalizedPhone = NormalizePhone(input.NewPhoneNumber);
        var otpCode = (input.OtpCode ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(normalizedPhone) || !PhoneRegex.IsMatch(normalizedPhone) || string.IsNullOrWhiteSpace(otpCode))
        {
            throw new UserFriendlyException(L["Profile:OtpInvalid"]);
        }

        var cacheKey = BuildOtpCacheKey(user.Id, "phone");
        await VerifyAndConsumeOtpAsync(cacheKey, user.Id, "Phone", normalizedPhone, otpCode);

        var changePhoneToken = await _userManager.GenerateChangePhoneNumberTokenAsync(user, normalizedPhone);
        var phoneResult = await _userManager.ChangePhoneNumberAsync(user, normalizedPhone, changePhoneToken);
        EnsureIdentitySucceeded(phoneResult);

        return await MapProfileDtoAsync(user);
    }

    public async Task<ChangePasswordResultDto> ChangePasswordAsync(CustomerChangePasswordDto input)
    {
        if (string.IsNullOrWhiteSpace(input.NewPassword))
        {
            throw new UserFriendlyException(L["Profile:NewPasswordRequired"]);
        }

        if (!string.Equals(input.NewPassword, input.ConfirmPassword, StringComparison.Ordinal))
        {
            throw new UserFriendlyException(L["Profile:PasswordConfirmMismatch"]);
        }

        var user = await GetCurrentUserEntityAsync();
        var nowUtc = DateTime.UtcNow;
        var lastPasswordChangedUtc = ParseUtcTimestamp(
            user.GetProperty<string?>(BookingHotelIdentityConsts.LastPasswordChangedAtUtcProperty));
        if (lastPasswordChangedUtc.HasValue)
        {
            var nextAllowedUtc = lastPasswordChangedUtc.Value.AddDays(PasswordChangeCooldownDays);
            if (nowUtc < nextAllowedUtc)
            {
                var remainingDays = Math.Max(1, (int)Math.Ceiling((nextAllowedUtc - nowUtc).TotalDays));
                throw new UserFriendlyException(L[
                    "Profile:PasswordChangeCooldownActive",
                    remainingDays,
                    nextAllowedUtc.ToLocalTime().ToString("dd/MM/yyyy")]);
            }
        }

        var hasPassword = await _userManager.HasPasswordAsync(user);

        if (hasPassword)
        {
            if (string.IsNullOrWhiteSpace(input.CurrentPassword))
            {
                throw new UserFriendlyException(L["Profile:CurrentPasswordRequired"]);
            }

            if (string.Equals(input.CurrentPassword, input.NewPassword, StringComparison.Ordinal))
            {
                throw new UserFriendlyException(L["Profile:NewPasswordMustDiffer"]);
            }

            var changeResult = await _userManager.ChangePasswordAsync(user, input.CurrentPassword, input.NewPassword);
            EnsureIdentitySucceeded(changeResult);
        }
        else
        {
            var addResult = await _userManager.AddPasswordAsync(user, input.NewPassword);
            EnsureIdentitySucceeded(addResult);
        }

        user.SetProperty(BookingHotelIdentityConsts.LastPasswordChangedAtUtcProperty, nowUtc.ToString("O"));
        var timestampResult = await _userManager.UpdateAsync(user);
        EnsureIdentitySucceeded(timestampResult);

        // Q3: Giữ nguyên phiên hiện tại và tự động thu hồi tất cả các phiên trên thiết bị khác
        var revokedOtherCount = await RevokeOtherSessionsAsync(user.Id, "PasswordChanged");

        return new ChangePasswordResultDto
        {
            RevokedOtherSessionsCount = revokedOtherCount
        };
    }

    public async Task<List<ActiveSessionDto>> GetActiveSessionsAsync()
    {
        var userId = CurrentUser.GetId();
        var utcNow = DateTime.UtcNow;
        var currentFamilyId = await ResolveCurrentTokenFamilyIdAsync();

        var activeTokens = await _refreshTokenRepository.GetActiveByUserIdAsync(userId, utcNow);

        var sessions = activeTokens
            .GroupBy(t => t.TokenFamilyId)
            .Select(g =>
            {
                var latest = g.OrderByDescending(x => x.CreatedAt).First();
                var earliest = g.OrderBy(x => x.CreatedAt).First();
                return new ActiveSessionDto
                {
                    TokenFamilyId = g.Key,
                    DeviceName = UserAgentParser.ToFriendlyDeviceName(latest.UserAgent),
                    UserAgent = latest.UserAgent,
                    IpAddress = latest.CreatedByIp,
                    CreatedAt = earliest.CreatedAt,
                    ExpiresAt = latest.ExpiresAt,
                    IsCurrentSession = currentFamilyId.HasValue && g.Key == currentFamilyId.Value
                };
            })
            .OrderByDescending(s => s.IsCurrentSession)
            .ThenByDescending(s => s.CreatedAt)
            .ToList();

        return sessions;
    }

    public async Task RevokeSessionAsync(Guid tokenFamilyId)
    {
        var userId = CurrentUser.GetId();
        var tokens = await _refreshTokenRepository.GetActiveByFamilyIdAsync(tokenFamilyId);
        var ownedTokens = tokens.Where(t => t.UserId == userId).ToList();

        if (ownedTokens.Count == 0)
        {
            return;
        }

        var utcNow = DateTime.UtcNow;
        foreach (var token in ownedTokens)
        {
            token.Revoke(utcNow, "RevokedByUser");
        }

        await _refreshTokenRepository.UpdateManyAsync(ownedTokens, autoSave: true);

        var currentFamilyId = await ResolveCurrentTokenFamilyIdAsync();
        if (currentFamilyId.HasValue && currentFamilyId.Value == tokenFamilyId)
        {
            _refreshTokenCookieService.ClearRefreshToken();
        }
    }

    public async Task LogoutAllDevicesAsync()
    {
        var userId = CurrentUser.GetId();
        await _refreshTokenDomainService.RevokeAllForUserAsync(userId, "LogoutAllDevices");
        _refreshTokenCookieService.ClearRefreshToken();
    }

    public async Task<CustomerProfileDto> LinkGoogleAsync(LinkGoogleAccountDto input)
    {
        var googleInfo = await _googleTokenValidator.ValidateAsync(input.IdToken);
        if (googleInfo == null || string.IsNullOrWhiteSpace(googleInfo.Subject))
        {
            throw new UserFriendlyException(L["Profile:GoogleTokenInvalid"]);
        }

        var user = await GetCurrentUserEntityAsync();

        // Kiểm tra GoogleId chưa bị liên kết với bất kỳ tài khoản nào khác
        using (DataFilter.Disable<IMultiTenant>())
        {
            var allUsers = await _userRepository.GetListAsync(u => u.Id != user.Id);
            var alreadyUsed = allUsers.Any(u =>
                string.Equals(
                    u.GetProperty<string?>(BookingHotelIdentityConsts.GoogleIdProperty),
                    googleInfo.Subject,
                    StringComparison.Ordinal));
            if (alreadyUsed)
            {
                throw new UserFriendlyException(L["Profile:GoogleAlreadyLinkedToOther"]);
            }
        }

        user.SetProperty(BookingHotelIdentityConsts.GoogleIdProperty, googleInfo.Subject);
        user.SetProperty(BookingHotelIdentityConsts.GoogleEmailProperty, googleInfo.Email);
        var updateResult = await _userManager.UpdateAsync(user);
        EnsureIdentitySucceeded(updateResult);

        return await MapProfileDtoAsync(user);
    }

    public async Task<CustomerProfileDto> UnlinkGoogleAsync()
    {
        var user = await GetCurrentUserEntityAsync();
        var nowUtc = DateTime.UtcNow;
        var lastPasswordChangedUtc = ParseUtcTimestamp(
            user.GetProperty<string?>(BookingHotelIdentityConsts.LastPasswordChangedAtUtcProperty));
        if (lastPasswordChangedUtc.HasValue)
        {
            var nextAllowedUtc = lastPasswordChangedUtc.Value.AddDays(PasswordChangeCooldownDays);
            if (nowUtc < nextAllowedUtc)
            {
                var remainingDays = Math.Max(1, (int)Math.Ceiling((nextAllowedUtc - nowUtc).TotalDays));
                throw new UserFriendlyException(L[
                    "Profile:PasswordChangeCooldownActive",
                    remainingDays,
                    nextAllowedUtc.ToLocalTime().ToString("dd/MM/yyyy")]);
            }
        }

        var hasPassword = await _userManager.HasPasswordAsync(user);
        if (!hasPassword)
        {
            throw new UserFriendlyException(L["Profile:CannotUnlinkGoogleWithoutPassword"]);
        }

        user.SetProperty(BookingHotelIdentityConsts.GoogleIdProperty, null);
        user.SetProperty(BookingHotelIdentityConsts.GoogleEmailProperty, null);
        var updateResult = await _userManager.UpdateAsync(user);
        EnsureIdentitySucceeded(updateResult);

        return await MapProfileDtoAsync(user);
    }

    private async Task<IdentityUser> GetCurrentUserEntityAsync()
    {
        var userId = CurrentUser.GetId();
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user == null)
        {
            using (DataFilter.Disable<IMultiTenant>())
            {
                user = await _userManager.FindByIdAsync(userId.ToString());
            }
        }

        if (user == null)
        {
            throw new UserFriendlyException(L["Profile:UserNotFound"]);
        }

        return user;
    }

    private async Task<CustomerProfileDto> MapProfileDtoAsync(IdentityUser user)
    {
        var hasPassword = await _userManager.HasPasswordAsync(user);
        var googleId = user.GetProperty<string?>(BookingHotelIdentityConsts.GoogleIdProperty);
        var isGoogleLinked = !string.IsNullOrWhiteSpace(googleId);
        var googleEmail = user.GetProperty<string?>(BookingHotelIdentityConsts.GoogleEmailProperty);
        if (isGoogleLinked && string.IsNullOrWhiteSpace(googleEmail))
        {
            googleEmail = user.Email;
        }

        var loginMethods = new List<string>();
        if (hasPassword) loginMethods.Add("Password");
        if (isGoogleLinked) loginMethods.Add("Google");

        var stats = await ComputeStatsAsync(user.Id);
        var lastProfileUpdatedUtc = ParseUtcTimestamp(
            user.GetProperty<string?>(BookingHotelIdentityConsts.LastProfileUpdatedAtUtcProperty));
        var lastPasswordChangedUtc = ParseUtcTimestamp(
            user.GetProperty<string?>(BookingHotelIdentityConsts.LastPasswordChangedAtUtcProperty));

        return new CustomerProfileDto
        {
            CustomerId = user.Id,
            AvatarUrl = user.GetProperty<string?>(BookingHotelIdentityConsts.AvatarUrlProperty),
            FirstName = user.Name ?? string.Empty,
            LastName = user.Surname ?? string.Empty,
            FullName = BuildFullName(user),
            Email = user.Email ?? string.Empty,
            EmailConfirmed = user.EmailConfirmed,
            PhoneNumber = user.PhoneNumber,
            PhoneNumberConfirmed = user.PhoneNumberConfirmed,
            DateOfBirth = user.GetProperty<string?>(BookingHotelIdentityConsts.DateOfBirthProperty),
            Gender = user.GetProperty<string?>(BookingHotelIdentityConsts.GenderProperty),
            Nationality = user.GetProperty<string?>(BookingHotelIdentityConsts.NationalityProperty),
            Address = user.GetProperty<string?>(BookingHotelIdentityConsts.AddressProperty),
            CreationTime = user.CreationTime,
            IsActive = user.IsActive,
            HasPassword = hasPassword,
            IsGoogleLinked = isGoogleLinked,
            GoogleEmail = isGoogleLinked ? googleEmail : null,
            LoginMethods = loginMethods,
            LastProfileUpdatedAt = lastProfileUpdatedUtc,
            NextProfileUpdateAllowedAt = lastProfileUpdatedUtc?.AddDays(ProfileUpdateCooldownDays),
            LastPasswordChangedAt = lastPasswordChangedUtc,
            NextPasswordChangeAllowedAt = lastPasswordChangedUtc?.AddDays(PasswordChangeCooldownDays),
            Stats = stats
        };
    }

    private static DateTime? ParseUtcTimestamp(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed))
        {
            return DateTime.SpecifyKind(parsed, DateTimeKind.Utc);
        }
        return null;
    }

    private async Task<CustomerProfileStatsDto> ComputeStatsAsync(Guid userId)
    {
        List<Booking> bookings;
        using (DataFilter.Disable<IMultiTenant>())
        {
            bookings = await _bookingRepository.GetListAsync(b => b.GuestId == userId);
        }

        var completedBookings = bookings.Where(b => b.BookingStatus == BookingStatus.Completed).ToList();
        var activeCount = bookings.Count(b =>
            b.BookingStatus == BookingStatus.PendingConfirmation ||
            b.BookingStatus == BookingStatus.PendingPayment ||
            b.BookingStatus == BookingStatus.Confirmed ||
            b.BookingStatus == BookingStatus.CheckedIn);

        var totalNights = completedBookings.Sum(b =>
            Math.Max(1, (b.CheckOutDate.Date - b.CheckInDate.Date).Days));

        return new CustomerProfileStatsDto
        {
            TotalBookings = bookings.Count,
            CompletedBookings = completedBookings.Count,
            ActiveBookings = activeCount,
            TotalStayedNights = totalNights
        };
    }

    private async Task EnsureEmailIsUniqueAsync(string email, Guid excludeUserId)
    {
        var normalized = email.Trim().ToUpperInvariant();
        using (DataFilter.Disable<IMultiTenant>())
        {
            var exists = await _userRepository.AnyAsync(u =>
                u.NormalizedEmail == normalized && u.Id != excludeUserId);
            if (exists)
            {
                throw new UserFriendlyException(L["Profile:EmailAlreadyInUse"]);
            }
        }
    }

    private async Task VerifyAndConsumeOtpAsync(
        string cacheKey,
        Guid userId,
        string channel,
        string targetValue,
        string otpCode)
    {
        var cached = await _otpCache.GetAsync(cacheKey);
        if (cached == null || cached.ExpiresAtUtc <= DateTime.UtcNow)
        {
            await _otpCache.RemoveAsync(cacheKey);
            throw new UserFriendlyException(L["Profile:OtpExpired"]);
        }

        if (!string.Equals(cached.TargetValue, targetValue, StringComparison.Ordinal))
        {
            throw new UserFriendlyException(L["Profile:OtpTargetMismatch"]);
        }

        var expectedHash = ComputeOtpHash(userId, channel, targetValue, otpCode);
        if (!CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(cached.OtpHash),
            Encoding.UTF8.GetBytes(expectedHash)))
        {
            cached.AttemptCount++;
            if (cached.AttemptCount >= MaxOtpAttempts)
            {
                await _otpCache.RemoveAsync(cacheKey);
                throw new UserFriendlyException(L["Profile:OtpMaxAttemptsExceeded"]);
            }

            var remainingTtl = cached.ExpiresAtUtc - DateTime.UtcNow;
            await _otpCache.SetAsync(cacheKey, cached, new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = remainingTtl > TimeSpan.FromSeconds(5)
                    ? remainingTtl
                    : TimeSpan.FromSeconds(5)
            });

            var remainingAttempts = MaxOtpAttempts - cached.AttemptCount;
            throw new UserFriendlyException(L["Profile:OtpInvalidWithRemaining", remainingAttempts]);
        }

        await _otpCache.RemoveAsync(cacheKey);
    }

    private async Task SendEmailChangeOtpAsync(string newEmail, string otpCode, string fullName)
    {
        var displayName = string.IsNullOrWhiteSpace(fullName) ? "Quý khách" : fullName;
        var subject = "[Booking Hotel] Mã OTP xác minh thay đổi Email";
        var body = $@"
<div style=""font-family: 'Segoe UI', Arial, sans-serif; max-width: 560px; margin: 0 auto; border: 1px solid #e5e7eb; border-radius: 12px; overflow: hidden;"">
  <div style=""background: #990000; color: #ffffff; padding: 20px 24px;"">
    <h2 style=""margin: 0; font-size: 18px;"">Booking Hotel — Xác minh địa chỉ Email mới</h2>
  </div>
  <div style=""padding: 24px; color: #111827; line-height: 1.6;"">
    <p>Xin chào <strong>{WebUtility.HtmlEncode(displayName)}</strong>,</p>
    <p>Bạn vừa yêu cầu thay đổi địa chỉ email tài khoản sang <strong>{WebUtility.HtmlEncode(newEmail)}</strong>.</p>
    <p>Vui lòng nhập mã xác minh OTP dưới đây để hoàn tất:</p>
    <div style=""margin: 18px 0; padding: 14px; background: #fef2f2; border: 1px dashed #990000; border-radius: 8px; text-align: center; font-size: 28px; font-weight: 800; letter-spacing: 6px; color: #990000;"">
      {otpCode}
    </div>
    <p style=""font-size: 13px; color: #6b7280;"">Mã có hiệu lực trong <strong>{OtpExpiryMinutes} phút</strong>. Nếu bạn không thực hiện yêu cầu này, hãy bỏ qua email này.</p>
  </div>
</div>";

        try
        {
            await _emailSender.SendAsync(newEmail, subject, body, isBodyHtml: true);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(
                ex,
                "[EmailOTP] Không gửi được SMTP email tới {Email}; ghi log OTP để kiểm thử Dev: {Otp}",
                newEmail,
                otpCode);
        }
    }

    private async Task<Guid?> ResolveCurrentTokenFamilyIdAsync()
    {
        var rawToken = _refreshTokenCookieService.GetRefreshToken();
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return null;
        }

        var hash = _refreshTokenDomainService.ComputeHash(rawToken);
        var tokenEntity = await _refreshTokenRepository.FindByTokenHashAsync(hash);
        return tokenEntity?.TokenFamilyId;
    }

    private async Task<int> RevokeOtherSessionsAsync(Guid userId, string reason)
    {
        var utcNow = DateTime.UtcNow;
        var currentFamilyId = await ResolveCurrentTokenFamilyIdAsync();
        var activeTokens = await _refreshTokenRepository.GetActiveByUserIdAsync(userId, utcNow);

        var otherTokens = currentFamilyId.HasValue
            ? activeTokens.Where(t => t.TokenFamilyId != currentFamilyId.Value).ToList()
            : activeTokens;

        if (otherTokens.Count == 0)
        {
            return 0;
        }

        foreach (var token in otherTokens)
        {
            token.Revoke(utcNow, reason);
        }

        await _refreshTokenRepository.UpdateManyAsync(otherTokens, autoSave: true);
        return otherTokens.Select(t => t.TokenFamilyId).Distinct().Count();
    }

    private static string BuildOtpCacheKey(Guid userId, string channel)
        => $"profile-otp:{userId:N}:{channel}";

    private static string GenerateSixDigitOtp()
        => RandomNumberGenerator.GetInt32(100000, 1000000).ToString(CultureInfo.InvariantCulture);

    private static string ComputeOtpHash(Guid userId, string channel, string targetValue, string otpCode)
    {
        var payload = $"{userId:N}|{channel}|{targetValue}|{otpCode}";
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes);
    }

    private static string NormalizePhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return string.Empty;
        var sb = new StringBuilder();
        var trimmed = phone.Trim();
        for (var i = 0; i < trimmed.Length; i++)
        {
            var c = trimmed[i];
            if (char.IsDigit(c) || (c == '+' && i == 0))
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }

    private static string BuildFullName(IdentityUser user)
    {
        var parts = new[] { user.Surname?.Trim(), user.Name?.Trim() }
            .Where(p => !string.IsNullOrWhiteSpace(p));
        var combined = string.Join(" ", parts);
        return string.IsNullOrWhiteSpace(combined) ? (user.UserName ?? user.Email ?? string.Empty) : combined;
    }

    private static string? DetectSafeImageExtension(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return ".jpg";
        if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47)
            return ".png";
        if (bytes.Length >= 12 &&
            bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46 &&
            bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50)
            return ".webp";
        return null;
    }

    private static void TryDeleteLocalAvatarFile(string? avatarUrl)
    {
        if (string.IsNullOrWhiteSpace(avatarUrl)) return;
        const string prefix = CustomerAvatarConsts.AvatarApiPrefix;
        if (!avatarUrl.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return;

        var fileName = Path.GetFileName(avatarUrl[prefix.Length..]);
        if (string.IsNullOrWhiteSpace(fileName)) return;

        var path = Path.Combine(CustomerAvatarConsts.GetAvatarsDirectoryPath(), fileName);
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Ignore IO cleanup failures
        }
    }

    private void EnsureIdentitySucceeded(Microsoft.AspNetCore.Identity.IdentityResult result)
    {
        if (result.Succeeded) return;
        var msg = string.Join("; ", result.Errors.Select(e => e.Description));
        throw new UserFriendlyException(string.IsNullOrWhiteSpace(msg) ? L["Profile:OperationFailed"] : msg);
    }
}
