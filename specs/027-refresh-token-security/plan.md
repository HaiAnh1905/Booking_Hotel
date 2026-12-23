# Kế Hoạch Kiến Trúc & Triển Khai: Bảo Mật Token & Cơ Chế Refresh Token Quay Vòng (RM-027)

**Feature**: `027-refresh-token-security` | **Ngày**: 2026-12-09  
**Đặc tả**: [spec.md](file:///d:/DFT/Booking_Hotel/BookingHotel/specs/027-refresh-token-security/spec.md)  
**Trạng thái Spec**: `Clarified`

---

## 1. Tóm Tắt Kiến Trúc

RM-027 nâng cấp toàn diện cơ chế xác thực JWT Standalone hiện tại của BookingHotel theo chuẩn OWASP / RFC 9700 cho Single-Page Applications mà vẫn giữ nguyên 100% phân lớp DDD của ABP Framework 10.7:

```
┌─────────────────────────┐          HTTPS + Credentials           ┌───────────────────────────────────┐
│   Angular SPA (4200)    │ ─────────────────────────────────────► │  ASP.NET Core / ABP Host (44386)  │
│                         │  Authorization: Bearer <RAM_JWT_15m>   │                                   │
│  InMemoryOAuthStorage   │  Cookie: bh_refresh_token=<HttpOnly>   │  HttpContextRefreshTokenCookie    │
│  (RAM only, NO storage) │ ◄───────────────────────────────────── │  AuthAppService (Refresh/Logout)  │
│                         │  JSON: { accessToken, expiresIn }      │  RefreshTokenDomainService        │
│  AuthHeaderInterceptor  │  Set-Cookie: bh_refresh_token=...      │  JwtTokenGenerator (15m TTL)      │
│  (401 queue + 1 refresh)│                                        │  EF Core: AppUserRefreshTokens    │
└─────────────────────────┘                                        └───────────────────────────────────┘
```

### Các quyết định kỹ thuật trọng yếu
1. **Tách biệt hoàn toàn Cookie HTTP khỏi tầng Application (Pure DDD)**:
   - Định nghĩa interface `IRefreshTokenCookieService` tại `BookingHotel.Application` (kèm implementation mặc định `NullRefreshTokenCookieService` phục vụ `Application.Tests` / `EntityFrameworkCore.Tests` mà không cần `HttpContext`).
   - Triển khai thật `HttpContextRefreshTokenCookieService` tại `BookingHotel.HttpApi` (dùng `IHttpContextAccessor` + `[Dependency(ReplaceServices = true)]`), tự động đọc/ghi/xóa Cookie `bh_refresh_token` với `HttpOnly = true`, `Path = "/api/app/auth"`, `Secure` và `SameSite` đọc từ `IConfiguration` (`AuthServer:RefreshTokenCookieSameSite`, `AuthServer:RefreshTokenCookieSecure`).
   - Cấu hình `appsettings.json`: Development mặc định `SameSite = "None"`, `Secure = true` (tương thích `http://localhost:4200` ↔ `https://localhost:44386` cùng `.AllowCredentials()` đã có sẵn trong `BookingHotelHttpApiHostModule.ConfigureCors`); Production mặc định `SameSite = "Lax"`, `Secure = true`.
2. **Access Token ngắn hạn & Refresh Token Quay vòng (SHA-256 Hash-Only)**:
   - `JwtTokenGenerator`: rút thời hạn Access Token xuống `AuthServer:AccessTokenExpirationMinutes` (mặc định **15 phút**).
   - `UserRefreshToken` (bảng `AppUserRefreshTokens`): sinh 64-byte CSPRNG (`RandomNumberGenerator.GetBytes(64)` → Base64Url), chỉ lưu băm **SHA-256** (`TokenHash` unique index), `TokenFamilyId`, `IsRememberMe`, `ExpiresAt` (24 giờ chuẩn / 15 ngày *Remember Me* — giữ nguyên mốc hết hạn tuyệt đối của family theo Hiến pháp Điều IX).
   - **Reuse Detection**: Khi nhận một Refresh Token đã có `RevokedAt != null`, `RefreshTokenDomainService` lập tức thu hồi toàn bộ bản ghi cùng `TokenFamilyId` (`RevokedReason = "TokenReuseDetected"`), xóa Cookie và ném `AbpAuthorizationException` (`401 Unauthorized`).
   - **Concurrency Protection**: Dùng khóa theo `TokenFamilyId` (tái sử dụng `SemaphoreSlim` theo key hoặc `IDistributedLock`) để tránh race condition khi nhiều tab cùng gọi `/refresh` sát nhau.
3. **Thu hồi tức thì trên toàn bộ điểm bảo mật**:
   - `AuthAppService.LogoutAsync(revokeAllSessions = false)`: thu hồi phiên hiện tại (hoặc tất cả nếu `true`) và xóa Cookie.
   - `AuthAppService.ChangePasswordAsync` & `ResetPasswordAsync`: thu hồi **tất cả** Refresh Token đang hoạt động của user (`RevokedReason = "PasswordChanged"`).
   - `IdentityUserManagementAppService` (khi Admin khóa / `SetActive(false)` / tắt tài khoản) và `BruteForceManager` (khi vượt ngưỡng khóa tài khoản): thu hồi toàn bộ Refresh Token của user (`RevokedReason = "AccountLocked"`).
   - `AuthAppService.RefreshAsync`: luôn kiểm tra lại `user.IsActive`, `!user.IsDeleted`, và `!await _userManager.IsLockedOutAsync(user)` trước khi cấp Access Token mới.
4. **Angular RAM-Only Storage + F5 Bootstrap + 401 Queue Interceptor**:
   - Tạo `InMemoryOAuthStorage` thay thế `window.localStorage` cho token provider `OAuthStorage` trong `app.config.ts`.
   - `CustomAuthService`: lưu `access_token` và `expires_at` duy nhất trong RAM (`InMemoryOAuthStorage`), dọn sạch mọi `access_token`/`expires_at` cũ còn sót trong `localStorage` khi `init()`, và gọi im lặng `POST /api/app/auth/refresh` (`withCredentials: true`) trong `init()` để khôi phục phiên khi nhấn `F5`.
   - Cập nhật `login.component.ts`, `change-password.component.ts` và mọi chỗ đang gọi `localStorage.setItem('access_token', ...)` sang dùng `CustomAuthService.setAccessToken(token, expiresIn)`.
   - Nâng cấp `AuthHeaderInterceptor`:
     - Gắn `withCredentials: true` cho mọi request tới `/api/app/auth/` (login, google-login, refresh, logout, change-password).
     - Gắn `Authorization: Bearer <memory_token>` và `__tenant` header từ bộ nhớ RAM.
     - Khi gặp `401 Unauthorized` (ngoại trừ các URL `/api/app/auth/*` và request đã retry): sử dụng lock `isRefreshing` + `refreshTokenSubject: BehaviorSubject<string | null>` để đảm bảo chỉ có **1** lần gọi `/api/app/auth/refresh` duy nhất; các request `401` song song chờ token mới rồi tự động replay; nếu refresh thất bại → dọn phiên RAM và điều hướng về `/auth/login` (nếu đang ở route yêu cầu đăng nhập).

---

## 2. Kiểm Tra Tuân Thủ Hiến Pháp (*Constitution Check*)

| Nguyên tắc | Đánh giá | Ghi chú |
| --- | --- | --- |
| **DDD Layering (ABP 10.7)** | PASS | `UserRefreshToken` & `RefreshTokenDomainService` tại `Domain`; `AuthAppService` & `IRefreshTokenCookieService` tại `Application`; `HttpContextRefreshTokenCookieService` tại `HttpApi`. |
| **Hiến pháp Điều IX (Max 15 ngày Remember Me)** | PASS | `RememberMeRefreshTokenExpirationDays = 15`, giữ cố định mốc hết hạn tuyệt đối cho cả `TokenFamilyId` (không gia hạn vô hạn qua sliding). |
| **Backend-Authoritative** | PASS | Mọi kiểm tra hiệu lực, quay vòng, phát hiện tái sử dụng, kiểm tra trạng thái tài khoản & thu hồi đều thực thi tại Backend. |
| **Zero Hardcoded Text (VI/EN)** | PASS | Khai báo đầy đủ khóa lỗi/trạng thái trong `vi.json`, `en.json` và chạy `npm run sync:i18n`. |
| **Zero Mock Data & Automated Testing** | PASS | Bổ sung Domain Unit Tests, EF Core Integration Tests và Angular Vitest Unit Tests (`*.spec.ts`). |

---

## 3. Cấu Trúc Tệp Dự Kiến

### Backend (`BookingHotel/src/`)
- **Domain**:
  - `BookingHotel.Domain/Identity/UserRefreshToken.cs` *(Mới)* — Entity lưu hash Refresh Token + trạng thái thu hồi/quay vòng.
  - `BookingHotel.Domain/Identity/IUserRefreshTokenRepository.cs` *(Mới)* — Repository chuẩn tìm theo `TokenHash`, thu hồi theo `TokenFamilyId` hoặc `UserId`.
  - `BookingHotel.Domain/Identity/RefreshTokenDomainService.cs` *(Mới)* — Sinh token CSPRNG, băm SHA-256, quay vòng + reuse detection, thu hồi.
- **EntityFrameworkCore**:
  - `BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContext.cs` *(Sửa)* — Thêm `DbSet<UserRefreshToken>` + cấu hình bảng `AppUserRefreshTokens` & indexes.
  - `BookingHotel.EntityFrameworkCore/Identity/EfCoreUserRefreshTokenRepository.cs` *(Mới)*
  - `BookingHotel.EntityFrameworkCore/Migrations/*_Add_User_Refresh_Tokens.cs` *(Mới)*
- **Application.Contracts**:
  - `BookingHotel.Application.Contracts/Auth/IAuthAppService.cs` *(Sửa)* — Thêm `RefreshAsync()`, `LogoutAsync(LogoutInputDto? input = null)`.
  - `BookingHotel.Application.Contracts/Auth/Dtos/LogoutInputDto.cs` *(Mới)*
- **Application**:
  - `BookingHotel.Application/Auth/IRefreshTokenCookieService.cs` *(Mới)* + `NullRefreshTokenCookieService.cs` *(Mới)*.
  - `BookingHotel.Application/Auth/JwtTokenGenerator.cs` *(Sửa)* — Access Token TTL 15 phút từ `IConfiguration`.
  - `BookingHotel.Application/Auth/AuthAppService.cs` *(Sửa)* — Phát hành Refresh Token Cookie trên toàn bộ luồng login, triển khai `RefreshAsync`, `LogoutAsync`, thu hồi token khi đổi/đặt lại mật khẩu.
  - `BookingHotel.Application/Identity/IdentityUserManagementAppService.cs` *(Sửa)* — Thu hồi Refresh Token khi khóa/vô hiệu hóa tài khoản.
- **HttpApi & HttpApi.Host**:
  - `BookingHotel.HttpApi/Auth/HttpContextRefreshTokenCookieService.cs` *(Mới)* — Đọc/ghi/xóa `HttpOnly` Cookie từ `IHttpContextAccessor`.
  - `BookingHotel.HttpApi.Host/appsettings.json` *(Sửa)* — Thêm cấu hình `AuthServer:AccessTokenExpirationMinutes`, `RefreshTokenExpirationHours`, `RememberMeRefreshTokenExpirationDays`, `RefreshTokenCookieSameSite`, `RefreshTokenCookieSecure`.
- **Localization**:
  - `BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json` & `en.json` *(Sửa)* — Thêm khóa `Auth:RefreshToken*`.

### Frontend (`BookingHotel/angular/src/app/`)
- `auth/services/in-memory-oauth-storage.ts` *(Mới)* — Triển khai `OAuthStorage` chỉ lưu trong RAM.
- `auth/services/custom-auth.service.ts` *(Sửa)* — Bỏ `localStorage`, thêm `setAccessToken()`, `clearMemorySession()`, `trySilentRefresh()`, gọi `POST /api/app/auth/refresh` khi `init()` và `POST /api/app/auth/logout` khi `logout()`.
- `auth/services/auth-header.interceptor.ts` *(Sửa)* — Đọc token từ `CustomAuthService` (RAM), bật `withCredentials: true` cho `/api/app/auth/*`, xếp hàng `401` với `BehaviorSubject` gọi duy nhất 1 `/refresh` rồi replay.
- `auth/services/auth-proxy.service.ts` *(Sửa)* — Bổ sung `refresh()` và `logout(revokeAllSessions?)` với `withCredentials: true`.
- `auth/login/login.component.ts` & `auth/change-password/change-password.component.ts` (và các điểm lưu token khác nếu có) *(Sửa)* — Dùng `CustomAuthService.setAccessToken(...)` thay vì `localStorage.setItem('access_token', ...)`.
- `app.config.ts` *(Sửa)* — Đổi provider `OAuthStorage` sang `InMemoryOAuthStorage`.

### Automated Tests
- `BookingHotel.Domain.Tests/Identity/RefreshTokenDomainServiceTests.cs` *(Mới)*
- `BookingHotel.Application.Tests/Auth/AuthRefreshTokenAppServiceTests.cs` *(Mới)*
- `BookingHotel.EntityFrameworkCore.Tests/EntityFrameworkCore/Applications/Auth/EfCoreAuthRefreshTokenAppServiceTests.cs` *(Mới)*
- `angular/src/app/auth/services/auth-header.interceptor.spec.ts` *(Mới)*
- `angular/src/app/auth/services/custom-auth.service.spec.ts` *(Mới)*

---

## 4. Lộ Trình Thực Thi Theo Pha

1. **Pha 1 — Domain & EF Core Migration**: Entity `UserRefreshToken`, `IUserRefreshTokenRepository`, `RefreshTokenDomainService`, cấu hình `DbContext`, sinh & chạy Migration `Add_User_Refresh_Tokens`.
2. **Pha 2 — Backend Auth, Cookie Service & Revocation Hooks**: `JwtTokenGenerator` (15m), `IRefreshTokenCookieService` + `HttpContextRefreshTokenCookieService`, mở rộng `AuthAppService` (`Login*`, `RefreshAsync`, `LogoutAsync`, `ChangePasswordAsync`, `ResetPasswordAsync`) và `IdentityUserManagementAppService`, cấu hình `appsettings.json` & i18n `vi.json`/`en.json`.
3. **Pha 3 — Angular RAM Storage, F5 Bootstrap & 401 Queue Interceptor**: `InMemoryOAuthStorage`, `CustomAuthService`, `AuthProxyService`, `AuthHeaderInterceptor`, cập nhật các component đăng nhập, chạy `npm run sync:i18n`.
4. **Pha 4 — Automated Tests & Verification**: Viết & chạy Domain Tests, EF Core Integration Tests, Angular Vitest Tests, `ngc --noEmit` và build `BookingHotel.HttpApi.Host`.
