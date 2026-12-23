# Mô Hình Dữ Liệu: Trang Hồ Sơ Cá Nhân Khách Hàng (RM-032)

**Feature:** `032-customer-profile`  
**Database Migrations:** **0 (Không cần EF Core Migration mới)**

---

## 1. Mở Rộng `IdentityUser` (`AbpUsers.ExtraProperties`)

| Key (`BookingHotelIdentityConsts`) | Kiểu | MaxLength | Mô tả |
| --- | --- | --- | --- |
| `AvatarUrl` | `string?` | 512 | Đường dẫn ảnh đại diện tương đối (`/uploads/avatars/...`) |
| `DateOfBirth` | `string?` | 10 | Ngày sinh chuẩn ISO `yyyy-MM-dd` |
| `Gender` | `string?` | 32 | `Male`, `Female`, `Other`, `PreferNotToSay` |
| `Nationality` | `string?` | 64 | Quốc tịch (VD: `VN`, `US`, hoặc tên quốc gia chuẩn) |
| `Address` | `string?` | 512 | Địa chỉ liên hệ |
| `GoogleEmail` | `string?` | 256 | Email tài khoản Google đang liên kết |
| `GoogleId` *(đã tồn tại)* | `string?` | 128 | Google Subject (`sub`) đã map sẵn cột trên `AbpUsers` |

### Trường Chuẩn Có Sẵn Trên `IdentityUser` (Tái Sử Dụng)
- `Id` (`Guid`, read-only — `CustomerId`)
- `Name` (`FirstName`), `Surname` (`LastName`)
- `Email`, `NormalizedEmail`, `EmailConfirmed`, `UserName`
- `PhoneNumber`, `PhoneNumberConfirmed`
- `CreationTime` (read-only — Ngày tham gia hệ thống)
- `IsActive` (read-only — Trạng thái tài khoản)
- `PasswordHash` (`HasPassword = !string.IsNullOrEmpty(PasswordHash)`)

---

## 2. Distributed Cache: `ProfileVerificationOtpCacheItem`

- **Cache Key:** `profile-otp:{userId}:{channel}` (`email` | `phone`)
- **TTL:** 10 phút (`AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10)`)

| Field | Kiểu | Mô tả |
| --- | --- | --- |
| `UserId` | `Guid` | Chủ sở hữu phiên OTP |
| `Channel` | `string` | `"Email"` hoặc `"Phone"` |
| `TargetValue` | `string` | Email mới (chuẩn hóa) hoặc Số điện thoại mới |
| `OtpHash` | `string` | SHA-256 hash của `"{userId}:{channel}:{target}:{otp}"` |
| `ExpiresAtUtc` | `DateTime` | Thời điểm hết hạn (UTC) |
| `LastSentAtUtc` | `DateTime` | Thời điểm gửi gần nhất (chặn resend < 60 giây) |
| `AttemptCount` | `int` | Số lần nhập sai (tối đa 5 lần → xóa cache) |

---

## 3. Tái Sử Dụng `UserRefreshToken` (`RM-027`) & `Booking` (`RM-015`)

- **`UserRefreshToken`**:
  - Truy vấn phiên hoạt động: `UserId == CurrentUser.Id && RevokedAt == null && ExpiresAt > UtcNow`.
  - Nhóm theo `TokenFamilyId` để mỗi thiết bị/trình duyệt là 1 mục duy nhất trong **Active Sessions**.
  - Thu hồi phiên: gọi `token.Revoke(utcNow, reason)` với các lý do chuẩn: `"RevokedByUser"`, `"LogoutAllDevices"`, `"PasswordChanged"`.
- **`Booking`**:
  - Truy vấn xuyên đa tenant (tắt `IMultiTenant` có kiểm soát bằng `b.GuestId == CurrentUser.Id`) để tổng hợp 4 chỉ số thống kê lưu trú thật: `TotalBookings`, `CompletedBookings`, `ActiveBookings`, `TotalStayedNights`.
