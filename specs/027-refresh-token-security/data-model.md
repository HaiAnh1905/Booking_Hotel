# Thiết Kế Dữ Liệu (Data Model): RM-027 Refresh Token Rotation

## 1. Thực thể `UserRefreshToken`

- **Bảng CSDL**: `AppUserRefreshTokens`
- **Namespace**: `BookingHotel.Identity`
- **Kế thừa**: `Entity<Guid>` (lưu ở Host DB / không áp `IMultiTenant` filter khi truy vấn theo `TokenHash` để hỗ trợ `RefreshAsync` cho cả user Host lẫn user Tenant mà không cần header `__tenant` trước khi giải mã phiên).

| Cột | Kiểu C# | Kiểu SQL | Bắt buộc | Mô tả |
| --- | --- | --- | --- | --- |
| `Id` | `Guid` | `uniqueidentifier` | PK | Khóa chính |
| `UserId` | `Guid` | `uniqueidentifier` | Có | ID của `IdentityUser` |
| `TenantId` | `Guid?` | `uniqueidentifier` | Không | `TenantId` của user (null nếu là Host user) |
| `TokenFamilyId` | `Guid` | `uniqueidentifier` | Có | Định danh chuỗi phiên đăng nhập (1 thiết bị / 1 lần đăng nhập) |
| `TokenHash` | `string` | `nvarchar(128)` | Có | Băm SHA-256 (Base64) của raw Refresh Token |
| `IsRememberMe` | `bool` | `bit` | Có | Cờ *Ghi nhớ đăng nhập* |
| `CreatedAt` | `DateTime` | `datetime2` | Có | Thời điểm cấp phát (UTC) |
| `ExpiresAt` | `DateTime` | `datetime2` | Có | Mốc hết hạn tuyệt đối (UTC): +24h (chuẩn) hoặc +15d (*Remember Me*) |
| `RevokedAt` | `DateTime?` | `datetime2` | Không | Thời điểm thu hồi/quay vòng (UTC); `null` = đang hoạt động |
| `RevokedReason` | `string?` | `nvarchar(128)` | Không | Lý do thu hồi (`Rotated`, `UserLogout`, `LogoutAll`, `TokenReuseDetected`, `PasswordChanged`, `AccountLocked`) |
| `ReplacedByTokenHash` | `string?` | `nvarchar(128)` | Không | `TokenHash` của token mới sau khi quay vòng |
| `CreatedByIp` | `string?` | `nvarchar(64)` | Không | Địa chỉ IP client (nếu có) |
| `UserAgent` | `string?` | `nvarchar(512)` | Không | Chuỗi User-Agent cắt gọn tối đa 512 ký tự |

## 2. Indexes

1. `IX_AppUserRefreshTokens_TokenHash` (**Unique**) trên `(TokenHash)` — Tra cứu O(1) khi gọi `/refresh` hoặc `/logout`.
2. `IX_AppUserRefreshTokens_TokenFamilyId` trên `(TokenFamilyId)` — Thu hồi nhanh cả family khi phát hiện *Reuse Detection*.
3. `IX_AppUserRefreshTokens_UserId_RevokedAt_ExpiresAt` trên `(UserId, RevokedAt, ExpiresAt)` — Thu hồi nhanh toàn bộ phiên đang hoạt động khi đổi mật khẩu / khóa tài khoản.

## 3. Quy tắc Bất biến (*Invariants*)

- `TokenHash` chỉ được tính qua `SHA256.HashData(Encoding.UTF8.GetBytes(rawToken))` → `Convert.ToBase64String(...)`.
- Khi quay vòng (`Rotate`), token mới giữ nguyên `TokenFamilyId`, `UserId`, `TenantId`, `IsRememberMe` và **`ExpiresAt` của token cũ** (absolute expiration cap — đảm bảo tổng thời gian phiên không bao giờ vượt quá 24h hoặc 15 ngày theo Hiến pháp Điều IX).
- `IsActive(DateTime utcNow)` trả về `RevokedAt == null && ExpiresAt > utcNow`.
