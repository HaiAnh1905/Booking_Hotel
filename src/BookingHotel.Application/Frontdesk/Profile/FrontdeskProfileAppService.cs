using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using BookingHotel.Approvals;
using BookingHotel.Auth;
using BookingHotel.Bookings;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.Payments;
using BookingHotel.Profile;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Content;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Users;

namespace BookingHotel.Frontdesk.Profile;

[RemoteService(IsEnabled = false)]
[Authorize(Roles = "Receptionist,HotelManager,TenantAdmin,SystemAdmin,admin")]
public class FrontdeskProfileAppService : FrontdeskAppServiceBase, IFrontdeskProfileAppService
{
    public const long MaxAvatarSizeBytes = 2 * 1024 * 1024;
    private const string AvatarApiPrefix = "/api/app/frontdesk/profile/avatar/";
    private const string ManagerAvatarApiPrefix = "/api/app/manager/profile/avatar/";

    private static readonly Regex PhoneRegex = new(@"^\+?[0-9]{8,15}$", RegexOptions.Compiled);
    private static readonly HashSet<string> AllowedAvatarMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/jpg",
        "image/png",
        "image/webp"
    };

    private readonly IdentityUserManager _userManager;
    private readonly IRepository<UserHotelAssignment, Guid> _assignmentRepository;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<StayOperationAuditLog, Guid> _stayAuditLogRepository;
    private readonly IRepository<OperationalApprovalTicket, Guid> _approvalTicketRepository;
    private readonly IRepository<PaymentTransaction, Guid> _paymentTransactionRepository;
    private readonly IUserRefreshTokenRepository _refreshTokenRepository;
    private readonly RefreshTokenDomainService _refreshTokenDomainService;
    private readonly IRefreshTokenCookieService _refreshTokenCookieService;

    public FrontdeskProfileAppService(
        IdentityUserManager userManager,
        IRepository<UserHotelAssignment, Guid> userHotelAssignmentRepository,
        IRepository<Hotel, Guid> hotelRepository,
        IRepository<StayOperationAuditLog, Guid> stayAuditLogRepository,
        IRepository<OperationalApprovalTicket, Guid> approvalTicketRepository,
        IRepository<PaymentTransaction, Guid> paymentTransactionRepository,
        IUserRefreshTokenRepository refreshTokenRepository,
        RefreshTokenDomainService refreshTokenDomainService,
        IRefreshTokenCookieService refreshTokenCookieService)
        : base(userHotelAssignmentRepository)
    {
        _userManager = userManager;
        _assignmentRepository = userHotelAssignmentRepository;
        _hotelRepository = hotelRepository;
        _stayAuditLogRepository = stayAuditLogRepository;
        _approvalTicketRepository = approvalTicketRepository;
        _paymentTransactionRepository = paymentTransactionRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _refreshTokenDomainService = refreshTokenDomainService;
        _refreshTokenCookieService = refreshTokenCookieService;
    }

    public async Task<FrontdeskProfileDto> GetAsync()
    {
        var user = await GetCurrentUserEntityAsync();
        return await MapProfileDtoAsync(user);
    }

    public async Task<FrontdeskProfileDto> UpdateAsync(UpdateFrontdeskProfileDto input)
    {
        var user = await GetCurrentUserEntityAsync();

        var firstName = input.FirstName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(firstName))
        {
            throw new UserFriendlyException(L["Profile:FirstNameRequired"]);
        }

        var lastName = string.IsNullOrWhiteSpace(input.LastName) ? null : input.LastName.Trim();

        // Q1: Số điện thoại cho phép Receptionist tự sửa trực tiếp (không cần OTP); Email công việc khóa chỉ đọc.
        string? normalizedPhone = null;
        if (!string.IsNullOrWhiteSpace(input.PhoneNumber))
        {
            normalizedPhone = NormalizePhone(input.PhoneNumber);
            if (!PhoneRegex.IsMatch(normalizedPhone))
            {
                throw new UserFriendlyException(L["Profile:PhoneInvalid"]);
            }
        }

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

        var address = string.IsNullOrWhiteSpace(input.Address) ? null : input.Address.Trim();

        user.Name = firstName;
        user.Surname = lastName;
        user.SetProperty(BookingHotelIdentityConsts.DateOfBirthProperty, normalizedDob);
        user.SetProperty(BookingHotelIdentityConsts.GenderProperty, normalizedGender);
        user.SetProperty(BookingHotelIdentityConsts.AddressProperty, address);
        user.SetProperty(BookingHotelIdentityConsts.LastProfileUpdatedAtUtcProperty, DateTime.UtcNow.ToString("O"));

        if (!string.Equals(user.PhoneNumber, normalizedPhone, StringComparison.Ordinal))
        {
            var phoneRes = await _userManager.SetPhoneNumberAsync(user, normalizedPhone);
            EnsureIdentitySucceeded(phoneRes);
        }

        // Q2: Không khóa 30 ngày đối với tài khoản vận hành nội bộ Receptionist.
        var updateRes = await _userManager.UpdateAsync(user);
        EnsureIdentitySucceeded(updateRes);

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
        await File.WriteAllBytesAsync(Path.Combine(avatarsDir, fileName), bytes);

        var oldAvatarUrl = user.GetProperty<string?>(BookingHotelIdentityConsts.AvatarUrlProperty);
        TryDeleteLocalAvatarFile(oldAvatarUrl);

        var newAvatarUrl = $"{AvatarApiPrefix}{fileName}";
        user.SetProperty(BookingHotelIdentityConsts.AvatarUrlProperty, newAvatarUrl);
        EnsureIdentitySucceeded(await _userManager.UpdateAsync(user));

        return new UploadAvatarResultDto { AvatarUrl = newAvatarUrl };
    }

    public async Task DeleteAvatarAsync()
    {
        var user = await GetCurrentUserEntityAsync();
        var oldAvatarUrl = user.GetProperty<string?>(BookingHotelIdentityConsts.AvatarUrlProperty);
        TryDeleteLocalAvatarFile(oldAvatarUrl);

        user.SetProperty(BookingHotelIdentityConsts.AvatarUrlProperty, null);
        EnsureIdentitySucceeded(await _userManager.UpdateAsync(user));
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

            EnsureIdentitySucceeded(await _userManager.ChangePasswordAsync(user, input.CurrentPassword, input.NewPassword));
        }
        else
        {
            EnsureIdentitySucceeded(await _userManager.AddPasswordAsync(user, input.NewPassword));
        }

        // Q2: Không khóa 30 ngày; chỉ ghi nhận mốc tham khảo.
        user.SetProperty(BookingHotelIdentityConsts.LastPasswordChangedAtUtcProperty, DateTime.UtcNow.ToString("O"));
        EnsureIdentitySucceeded(await _userManager.UpdateAsync(user));

        // Giữ nguyên phiên hiện tại và tự động thu hồi toàn bộ phiên trên các thiết bị khác.
        var revokedOtherCount = await RevokeOtherSessionsAsync(user.Id, "PasswordChanged");
        return new ChangePasswordResultDto { RevokedOtherSessionsCount = revokedOtherCount };
    }

    public async Task<List<ActiveSessionDto>> GetActiveSessionsAsync()
    {
        var userId = CurrentUser.GetId();
        var utcNow = DateTime.UtcNow;
        var currentFamilyId = await ResolveCurrentTokenFamilyIdAsync();

        var activeTokens = await _refreshTokenRepository.GetActiveByUserIdAsync(userId, utcNow);
        return activeTokens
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
    }

    public async Task RevokeSessionAsync(Guid tokenFamilyId)
    {
        var userId = CurrentUser.GetId();
        var tokens = await _refreshTokenRepository.GetActiveByFamilyIdAsync(tokenFamilyId);
        var ownedTokens = tokens.Where(t => t.UserId == userId).ToList();
        if (ownedTokens.Count == 0) return;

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

    private async Task<FrontdeskProfileDto> MapProfileDtoAsync(IdentityUser user)
    {
        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        var hasPassword = await _userManager.HasPasswordAsync(user);

        // Ràng buộc 1–1 cố định: ưu tiên IsPrimary, sau đó AssignedDate mới nhất.
        var assignments = await _assignmentRepository.GetListAsync(a => a.UserId == user.Id && a.IsActive);
        var primaryAssignment = assignments
            .OrderByDescending(a => a.IsPrimary)
            .ThenByDescending(a => a.AssignedDate)
            .FirstOrDefault();

        FrontdeskAssignedHotelDto? assignedHotel = null;
        if (primaryAssignment != null)
        {
            var hotel = await _hotelRepository.FindAsync(primaryAssignment.HotelId);
            if (hotel != null)
            {
                assignedHotel = new FrontdeskAssignedHotelDto
                {
                    HotelId = hotel.Id,
                    Name = hotel.Name,
                    Code = hotel.Code,
                    City = hotel.City,
                    Address = hotel.Address,
                    IsOperating = hotel.Status == HotelStatus.Operating,
                    IsPrimary = primaryAssignment.IsPrimary
                };
            }
        }

        // 3 KPI tác nghiệp thật của chính Receptionist trong phạm vi CurrentTenant.Id.
        var stayOperationsCount = await _stayAuditLogRepository.CountAsync(x => x.ActorUserId == user.Id);
        var submittedApprovalsCount = await _approvalTicketRepository.CountAsync(x => x.RequestedByStaffId == user.Id);
        var recordedPaymentsCount = await _paymentTransactionRepository.CountAsync(x => x.ProcessedByUserId == user.Id);

        return new FrontdeskProfileDto
        {
            UserId = user.Id,
            UserName = user.UserName ?? string.Empty,
            AvatarUrl = user.GetProperty<string?>(BookingHotelIdentityConsts.AvatarUrlProperty),
            FirstName = user.Name ?? string.Empty,
            LastName = user.Surname ?? string.Empty,
            FullName = BuildFullName(user),
            Email = user.Email ?? string.Empty,
            PhoneNumber = user.PhoneNumber,
            DateOfBirth = user.GetProperty<string?>(BookingHotelIdentityConsts.DateOfBirthProperty),
            Gender = user.GetProperty<string?>(BookingHotelIdentityConsts.GenderProperty),
            Address = user.GetProperty<string?>(BookingHotelIdentityConsts.AddressProperty),
            CreationTime = user.CreationTime,
            IsActive = user.IsActive,
            HasPassword = hasPassword,
            TenantName = CurrentTenant.Name,
            Roles = roles,
            AssignedHotel = assignedHotel,
            LastProfileUpdatedAt = ParseUtcTimestamp(user.GetProperty<string?>(BookingHotelIdentityConsts.LastProfileUpdatedAtUtcProperty)),
            LastPasswordChangedAt = ParseUtcTimestamp(user.GetProperty<string?>(BookingHotelIdentityConsts.LastPasswordChangedAtUtcProperty)),
            Stats = new FrontdeskProfileStatsDto
            {
                HandledStayOperationsCount = (int)stayOperationsCount,
                SubmittedApprovalsCount = (int)submittedApprovalsCount,
                RecordedPaymentsCount = (int)recordedPaymentsCount
            }
        };
    }

    private async Task<Guid?> ResolveCurrentTokenFamilyIdAsync()
    {
        var rawToken = _refreshTokenCookieService.GetRefreshToken();
        if (string.IsNullOrWhiteSpace(rawToken)) return null;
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

        if (otherTokens.Count == 0) return 0;

        foreach (var token in otherTokens)
        {
            token.Revoke(utcNow, reason);
        }
        await _refreshTokenRepository.UpdateManyAsync(otherTokens, autoSave: true);
        return otherTokens.Select(t => t.TokenFamilyId).Distinct().Count();
    }

    private static DateTime? ParseUtcTimestamp(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed)
            ? DateTime.SpecifyKind(parsed, DateTimeKind.Utc)
            : null;
    }

    private static string NormalizePhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return string.Empty;
        var sb = new StringBuilder();
        var trimmed = phone.Trim();
        for (var i = 0; i < trimmed.Length; i++)
        {
            var c = trimmed[i];
            if (char.IsDigit(c) || (c == '+' && i == 0)) sb.Append(c);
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
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return ".jpg";
        if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) return ".png";
        if (bytes.Length >= 12 &&
            bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46 &&
            bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50) return ".webp";
        return null;
    }

    // F1: Nhận diện cả 3 prefix (frontdesk, manager, customer) để nhân sự kiêm nhiệm không để sót tệp cũ.
    private static void TryDeleteLocalAvatarFile(string? avatarUrl)
    {
        if (string.IsNullOrWhiteSpace(avatarUrl)) return;
        string? fileName = null;
        if (avatarUrl.StartsWith(AvatarApiPrefix, StringComparison.OrdinalIgnoreCase))
            fileName = Path.GetFileName(avatarUrl[AvatarApiPrefix.Length..]);
        else if (avatarUrl.StartsWith(ManagerAvatarApiPrefix, StringComparison.OrdinalIgnoreCase))
            fileName = Path.GetFileName(avatarUrl[ManagerAvatarApiPrefix.Length..]);
        else if (avatarUrl.StartsWith(CustomerAvatarConsts.AvatarApiPrefix, StringComparison.OrdinalIgnoreCase))
            fileName = Path.GetFileName(avatarUrl[CustomerAvatarConsts.AvatarApiPrefix.Length..]);

        if (string.IsNullOrWhiteSpace(fileName)) return;
        try
        {
            var path = Path.Combine(CustomerAvatarConsts.GetAvatarsDirectoryPath(), fileName);
            if (File.Exists(path)) File.Delete(path);
        }
        catch { }
    }

    private void EnsureIdentitySucceeded(Microsoft.AspNetCore.Identity.IdentityResult result)
    {
        if (result.Succeeded) return;
        var msg = string.Join("; ", result.Errors.Select(e => e.Description));
        throw new UserFriendlyException(string.IsNullOrWhiteSpace(msg) ? L["Profile:OperationFailed"] : msg);
    }
}
