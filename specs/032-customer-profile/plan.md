# Kế Hoạch Triển Khai Kỹ Thuật: Trang Hồ Sơ Cá Nhân Khách Hàng (RM-032)

**Nhánh / Thư mục:** `032-customer-profile`  
**Ngày tạo:** 2026-12-18  
**Spec:** [spec.md](./spec.md)  
**Trạng thái:** Ready for Tasks (`/speckit.tasks RM-032`)

---

## 1. Tóm Tắt Kiến Trúc & Quyết Định Kỹ Thuật

### 1.1. Lưu Trữ Dữ Liệu Hồ Sơ (0 EF Core Migration!)
- Tái sử dụng hoàn toàn **ABP `IdentityUser.ExtraProperties`** (cột JSON `ExtraProperties` có sẵn trên `AbpUsers`, đã cấu hình chuẩn trong `BookingHotelModuleExtensionConfigurator.cs`) cho các trường mở rộng mới của Khách hàng:
  - `AvatarUrl` (`string?`, max 512)
  - `DateOfBirth` (`string?` chuẩn ISO `yyyy-MM-dd`, tránh lệch múi giờ ngày sinh)
  - `Gender` (`string?`: `Male` | `Female` | `Other` | `PreferNotToSay`)
  - `Nationality` (`string?`, max 64)
  - `Address` (`string?`, max 512)
  - `GoogleEmail` (`string?`, max 256 — lưu email Google khi liên kết để hiển thị rõ trên UI Bảo mật)
- Tái sử dụng cột sẵn có `GoogleId` (`BookingHotelIdentityConsts.GoogleIdProperty`) đã được `AuthAppService` sử dụng cho đăng nhập Google GIS (`RM-001`).
- **Lợi ích:** **0 EF Core Migration**, không phá vỡ bất kỳ test hay schema nào hiện tại, lưu nguyên tử qua `IdentityUserManager.UpdateAsync(user)`.

### 1.2. Xác Minh OTP (Email & Số Điện Thoại)
- Lưu trạng thái OTP trong `IDistributedCache<ProfileVerificationOtpCacheItem>` (cùng mẫu thiết kế với `UserRegistrationStateCacheItem` của `RM-001`):
  - Key: `profile-otp:{userId}:{channel}` (`email` | `phone`)
  - Lưu: `TargetValue`, `OtpHash` (SHA-256 + salt, không lưu plaintext), `ExpiresAtUtc` (10 phút), `AttemptCount` (tối đa 5 lần), `LastSentAtUtc` (cooldown 60 giây).
- **Email OTP**: gửi trực tiếp qua `IEmailSender` có sẵn (mẫu HTML gọn sạch chuẩn thương hiệu `Booking Hotel`).
- **Phone OTP (`Q1`)**: định nghĩa interface `IPhoneOtpSender` (`BookingHotel.Profile`) + triển khai mặc định `FallbackPhoneOtpSender`:
  - Kiểm tra cấu hình SMS Gateway (sẵn sàng cắm provider thật khi có `Sms:Provider` config).
  - Ở môi trường Local/Dev: tự động fallback gửi mã OTP qua **Email đã xác minh của tài khoản** kèm log cảnh báo `ILogger` để test trọn luồng OTP từ đầu đến cuối; trả `DeliveryChannel` (`"Sms"` | `"EmailFallback"`) và `MaskedDestination` về UI để thông báo minh bạch cho khách.
- **Đổi Email (`Q2`)**: khi xác minh OTP thành công, cập nhật `Email`, `NormalizedEmail`, `EmailConfirmed = true`, và nếu `UserName` cũ khớp `Email` cũ (không phân biệt hoa thường) thì đồng bộ `UserName` sang Email mới qua `IdentityUserManager.SetUserNameAsync`.

### 1.3. Upload & Lưu Trữ Avatar
- Endpoint `POST /api/app/customer/profile/avatar` nhận `IFormFile` (`[RequestSizeLimit(3 * 1024 * 1024)]`), chuyển thành `IRemoteStreamContent` tương tự `HotelController.UploadImageAsync`.
- Kiểm tra nghiêm ngặt: chỉ cho phép `image/jpeg`, `image/png`, `image/webp`, kích thước ≤ 2MB, kiểm tra magic bytes cơ bản.
- Lưu tệp tại `wwwroot/uploads/avatars/{userId}_{guid}{ext}`, trả về URL tương đối `/uploads/avatars/...`; tự dọn tệp avatar cũ của user đó khi thay ảnh hoặc khi bấm xóa ảnh (`DELETE /api/app/customer/profile/avatar`).

### 1.4. Bảo Mật Tài Khoản & Phiên Đăng Nhập (`RM-027` + `RM-001`)
- **Đổi mật khẩu (`Q3`)**:
  - Kiểm tra `await _userManager.HasPasswordAsync(user)`:
    - Nếu `true`: gọi `_userManager.ChangePasswordAsync(user, input.CurrentPassword, input.NewPassword)`.
    - Nếu `false` (tài khoản Google chưa có mật khẩu): gọi `_userManager.AddPasswordAsync(user, input.NewPassword)`.
  - Sau khi đổi mật khẩu thành công: đọc Refresh Token hiện tại từ HttpOnly Cookie (`IRefreshTokenCookieService.GetRefreshToken()`), xác định `currentTokenFamilyId`, và thu hồi toàn bộ `UserRefreshToken` đang hoạt động của `CurrentUser.Id` có `TokenFamilyId != currentTokenFamilyId` với lý do `"PasswordChanged"` — **giữ nguyên phiên hiện tại, đăng xuất tất cả thiết bị khác**.
- **Active Sessions (`UserRefreshToken`)**:
  - Truy vấn `IUserRefreshTokenRepository.GetActiveByUserIdAsync(userId, utcNow)`, nhóm theo `TokenFamilyId` (lấy bản ghi mới nhất của mỗi family), phân tích `UserAgent` thành nhãn dễ đọc (`Chrome trên Windows`, `Safari trên iPhone`...), đối chiếu cookie hiện tại để gán `IsCurrentSession = true`.
- **Revoke 1 phiên / Logout All Devices**:
  - Thu hồi theo `TokenFamilyId` (xác minh thuộc `CurrentUser.Id`) hoặc thu hồi toàn bộ `GetActiveByUserIdAsync` với lý do `"LogoutAllDevices"` + gọi `_refreshTokenCookieService.ClearRefreshTokenCookie()`.
- **Quản lý liên kết Google**:
  - Trạng thái liên kết đọc từ `GoogleIdProperty` (`BookingHotelIdentityConsts.GoogleIdProperty`) + `GoogleEmailProperty`.
  - **Liên kết Google**: xác thực `IdToken` qua `IGoogleTokenValidator.ValidateAsync(...)`, kiểm tra chưa có tài khoản nào khác mang `GoogleId == googleInfo.Subject` (chặn gắn trùng), cập nhật `GoogleId` & `GoogleEmail`.
  - **Hủy liên kết Google**: kiểm tra bắt buộc `await _userManager.HasPasswordAsync(user) == true`; nếu chưa có mật khẩu thì ném `UserFriendlyException` hướng dẫn đặt mật khẩu trước; nếu hợp lệ thì xóa `GoogleId` & `GoogleEmail`.

### 1.5. Thống Kê Lưu Trú Thật (100% Backend-Authoritative)
- Trong `CustomerProfileAppService.GetAsync()`, truy vấn bảng `Booking` với `DataFilter.Disable<IMultiTenant>()` kèm điều kiện cứng `b.GuestId == currentUserId`:
  - `TotalBookings = bookings.Count`
  - `CompletedBookings = bookings.Count(b => b.BookingStatus == BookingStatus.Completed)`
  - `ActiveBookings = bookings.Count(b => b.BookingStatus is PendingConfirmation or PendingPayment or Confirmed or CheckedIn)`
  - `TotalStayedNights = bookings.Where(b => b.BookingStatus == BookingStatus.Completed).Sum(b => Math.Max(1, (b.CheckOutDate.Date - b.CheckInDate.Date).Days))`

---

## 2. Cấu Trúc Thư Mục & Tệp Triển Khai

### 2.1. Backend (`BookingHotel/src/`)
| Layer | Tệp | Vai trò |
| --- | --- | --- |
| `Domain.Shared` | `Identity/BookingHotelIdentityConsts.cs` | Thêm hằng `AvatarUrlProperty`, `DateOfBirthProperty`, `GenderProperty`, `NationalityProperty`, `AddressProperty`, `GoogleEmailProperty` |
| `Domain.Shared` | `BookingHotelModuleExtensionConfigurator.cs` | Khai báo 6 ExtraProperties cho `IdentityUser` |
| `Domain.Shared` | `Profile/CustomerGender.cs` | Enum/constants giới tính (`Male`, `Female`, `Other`, `PreferNotToSay`) |
| `Domain.Shared` | `Localization/BookingHotel/vi.json`, `en.json` | Khóa i18n `Profile:*` song ngữ VI/EN |
| `Application.Contracts` | `Profile/CustomerProfileDtos.cs` | Toàn bộ Input/Output DTO cho Profile, Stats, OTP, Password, Sessions, Google |
| `Application.Contracts` | `Profile/ICustomerProfileAppService.cs` | Contract đầy đủ cho `CustomerProfileAppService` |
| `Application` | `Profile/ProfileVerificationOtpCacheItem.cs` | Cache item lưu OTP đổi Email/SĐT (hash, TTL, attempt count, cooldown) |
| `Application` | `Profile/IPhoneOtpSender.cs` & `FallbackPhoneOtpSender.cs` | Trừu tượng gửi OTP SĐT (`Q1`: SMS config / fallback Email + Dev log) |
| `Application` | `Profile/UserAgentParser.cs` | Helper phân tích `UserAgent` thành tên thiết bị/trình duyệt dễ đọc |
| `Application` | `Profile/CustomerProfileAppService.cs` | Nghiệp vụ chính (Profile Overview, Personal Info, Avatar, Email/Phone OTP, Password, Active Sessions, Logout All, Google Link/Unlink) |
| `HttpApi` | `Controllers/Profile/CustomerProfileController.cs` | REST Controller `/api/app/customer/profile/...` + `IFormFile` upload avatar |
| `Application.Tests` | `Profile/CustomerProfileAppServiceTests.cs` | Integration/Unit tests cho Profile, Validation, OTP, Email uniqueness, Password + Session revoke, Google Unlink guard |

### 2.2. Frontend (`BookingHotel/angular/src/app/`)
| Tệp | Vai trò |
| --- | --- |
| `public/services/customer-profile.service.ts` | REST client gọi toàn bộ `/api/app/customer/profile/...` + Signal trạng thái hồ sơ chia sẻ cho Header & Checkout |
| `public/profile/customer-profile.component.ts` / `.html` / `.scss` | Trang `/profile` chuẩn Concept Khách hàng (`#990000` / `#000000` / `#FFFFFF`) với 3 phần: **Tổng quan hồ sơ** (Header card + 4 KPI cards), **Thông tin cá nhân** (Avatar upload/xóa, form cá nhân + modal xác minh OTP Email & SĐT), **Bảo mật** (Đổi/Đặt mật khẩu, Forgot Password, Active Sessions + Revoke + Logout All, Quản lý liên kết Google) |
| `app.routes.ts` (hoặc public routes) | Khai báo route `/profile` gắn `authGuard` |
| `layout/...` (Header Khách hàng) | Hiển thị Avatar mới nhất & gắn mục menu **Hồ sơ cá nhân (`/profile`)** |
| `public/booking/booking-checkout/booking-checkout.component.ts` | Tự động điền `guestFullName`, `guestEmail`, `guestPhone` từ `CustomerProfileService` khi khách đã đăng nhập |
| `shared/i18n/fallback-localizations.ts` | Đồng bộ khóa `Profile:*` song ngữ VI/EN |

---

## 3. Kiểm Tra Hiến Pháp Dự Án (Constitution Check)

- [x] **Zero Mock Data**: 4 KPI thống kê, danh sách phiên hoạt động và trạng thái Google 100% truy vấn thật từ Backend.
- [x] **Backend-Authoritative**: Xác thực `CurrentUser.Id`, khóa trường hệ thống, kiểm tra trùng email, xác minh OTP và thu hồi phiên đều thực thi tại Backend.
- [x] **Zero Native Controls**: Dùng `<bh-date-input>` cho Ngày sinh, `<bh-searchable-select>` cho Giới tính & Quốc tịch, `<bh-modal>` cho modal xác minh OTP & xác nhận đăng xuất tất cả thiết bị.
- [x] **Theme Khách hàng (`RM-004`/`RM-013`)**: Đỏ sẫm `#990000`, Đen `#000000`, Nền Trắng `#FFFFFF`, tối ưu responsive.
- [x] **Song ngữ VI/EN**: 100% khóa `Profile:*` đồng bộ giữa `vi.json`, `en.json`, và `fallback-localizations.ts`.
