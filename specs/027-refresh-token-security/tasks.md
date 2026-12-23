# Danh Sách Công Việc (Tasks): RM-027 Bảo Mật Token & Cơ Chế Refresh Token Quay Vòng

**Feature**: `027-refresh-token-security` | **Ngày tạo**: 2026-12-09  
**Tham chiếu**: [spec.md](file:///d:/DFT/Booking_Hotel/BookingHotel/specs/027-refresh-token-security/spec.md) · [plan.md](file:///d:/DFT/Booking_Hotel/BookingHotel/specs/027-refresh-token-security/plan.md) · [data-model.md](file:///d:/DFT/Booking_Hotel/BookingHotel/specs/027-refresh-token-security/data-model.md) · [auth-refresh-api.md](file:///d:/DFT/Booking_Hotel/BookingHotel/specs/027-refresh-token-security/contracts/auth-refresh-api.md)

**Tổng số task**: **20 tasks** (`T001`–`T020`) chia thành 4 pha.

---

## Pha 1 — Domain, EF Core & Database Migration (`US1`, `US3`)

- [x] **T001** [US1][US3] Tạo thực thể `UserRefreshToken` trong `BookingHotel/src/BookingHotel.Domain/Identity/UserRefreshToken.cs` gồm đầy đủ thuộc tính (`UserId`, `TenantId`, `TokenFamilyId`, `TokenHash`, `IsRememberMe`, `CreatedAt`, `ExpiresAt`, `RevokedAt`, `RevokedReason`, `ReplacedByTokenHash`, `CreatedByIp`, `UserAgent`) cùng các phương thức domain `IsActive(utcNow)`, `Revoke(utcNow, reason, replacedByTokenHash?)`.
- [x] **T002** [US1][US3] Tạo interface `IUserRefreshTokenRepository` trong `BookingHotel/src/BookingHotel.Domain/Identity/IUserRefreshTokenRepository.cs` với các hàm `FindByTokenHashAsync`, `GetActiveByFamilyIdAsync`, `GetActiveByUserIdAsync`.
- [x] **T003** [US1][US3] Tạo `RefreshTokenDomainService` trong `BookingHotel/src/BookingHotel.Domain/Identity/RefreshTokenDomainService.cs` triển khai: sinh token CSPRNG 64 byte (Base64Url), băm SHA-256 (`ComputeHash`), `IssueAsync` (tạo `TokenFamilyId` mới, hạn 24h chuẩn / 15 ngày *Remember Me*), `RotateAsync` (kiểm tra hết hạn + **Reuse Detection** thu hồi toàn bộ `TokenFamilyId` nếu token đã bị thu hồi + khóa đồng thời theo `TokenFamilyId` + bảo toàn `ExpiresAt` tuyệt đối), `RevokeByRawTokenAsync`, `RevokeAllForUserAsync`.
- [x] **T004** [US1] Cập nhật `BookingHotel/src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContext.cs` thêm `DbSet<UserRefreshToken> UserRefreshTokens`, cấu hình bảng `AppUserRefreshTokens` và 3 index (`TokenHash` Unique, `TokenFamilyId`, `(UserId, RevokedAt, ExpiresAt)`).
- [x] **T005** [US1] Tạo `EfCoreUserRefreshTokenRepository` trong `BookingHotel/src/BookingHotel.EntityFrameworkCore/Identity/EfCoreUserRefreshTokenRepository.cs` triển khai `IUserRefreshTokenRepository`.
- [x] **T006** [US1] Sinh EF Core Migration `Add_User_Refresh_Tokens` và chạy `BookingHotel.DbMigrator` để áp dụng bảng `AppUserRefreshTokens` vào SQL Server.

---

## Pha 2 — Backend Auth, Cookie Service, Revocation & i18n (`US1`, `US3`, `US4`)

- [x] **T007** [US1] Cập nhật `BookingHotel/src/BookingHotel.Application/Auth/JwtTokenGenerator.cs` rút thời hạn Access Token xuống cấu hình `AuthServer:AccessTokenExpirationMinutes` (mặc định **15 phút**), giữ nguyên toàn bộ Claims (`sub`, `tenantid`, `role`, `TenantAdmin`, `should_change_password`, `remember_me`).
- [x] **T008** [US1] Tạo `LogoutInputDto` trong `BookingHotel/src/BookingHotel.Application.Contracts/Auth/Dtos/LogoutInputDto.cs` và bổ sung `RefreshAsync()` + `LogoutAsync(LogoutInputDto? input = null)` vào `IAuthAppService.cs`.
- [x] **T009** [US1] Tạo `IRefreshTokenCookieService` và `NullRefreshTokenCookieService` trong `BookingHotel/src/BookingHotel.Application/Auth/` (giữ thuần khiết DDD không phụ thuộc `AspNetCore` ở Application layer).
- [x] **T010** [US1] Tạo `HttpContextRefreshTokenCookieService` trong `BookingHotel/src/BookingHotel.HttpApi/Auth/HttpContextRefreshTokenCookieService.cs` (`[Dependency(ReplaceServices = true)]`), đọc/ghi/xóa Cookie `bh_refresh_token` với `HttpOnly = true`, `Path = "/api/app/auth"`, `Secure` & `SameSite` từ `IConfiguration`, đồng thời lấy `IpAddress` và `UserAgent` của request; cập nhật `BookingHotel/src/BookingHotel.HttpApi.Host/appsettings.json` thêm mục cấu hình `AuthServer:*`.
- [x] **T011** [US1][US3][US4] Cập nhật `BookingHotel/src/BookingHotel.Application/Auth/AuthAppService.cs`:
  - Phát hành Refresh Token + gắn Cookie trên toàn bộ các luồng đăng nhập (`LoginWithEmailAsync`, `LoginWithGoogleAsync` và các luồng hoàn tất onboarding cấp token).
  - Triển khai `RefreshAsync()` (`[AllowAnonymous]`): đọc Cookie, kiểm tra user `IsActive` & `!IsLockedOut`, quay vòng qua `RefreshTokenDomainService`, cấp Access Token 15 phút mới + ghi Cookie mới; nếu thất bại / reuse detected thì xóa Cookie và ném `AbpAuthorizationException` (`401`).
  - Triển khai `LogoutAsync(LogoutInputDto? input = null)` (`[AllowAnonymous]`): thu hồi phiên hiện tại (hoặc toàn bộ nếu `RevokeAllSessions == true`) và xóa Cookie.
  - Thu hồi toàn bộ Refresh Token của user trong `ChangePasswordAsync` và `ResetPasswordAsync` (`RevokedReason = "PasswordChanged"`).
- [x] **T012** [US4] Cập nhật `BookingHotel/src/BookingHotel.Application/Identity/IdentityUserManagementAppService.cs` (khi Admin khóa / vô hiệu hóa tài khoản) và `BookingHotel/src/BookingHotel.Application/Security/BruteForceManager.cs` (khi tài khoản bị khóa do brute-force) để gọi `RefreshTokenDomainService.RevokeAllForUserAsync(user.Id, "AccountLocked")`.
- [x] **T013** [US1][US3][US4] Thêm đầy đủ khóa đa ngôn ngữ `Auth:RefreshToken*` vào `BookingHotel/src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json` và `en.json`.

---

## Pha 3 — Angular RAM Storage, F5 Bootstrap & 401 Queue Interceptor (`US1`, `US2`, `US4`)

- [x] **T014** [US1] Tạo `InMemoryOAuthStorage` trong `BookingHotel/angular/src/app/auth/services/in-memory-oauth-storage.ts` và đổi provider `OAuthStorage` trong `BookingHotel/angular/src/app/app.config.ts` sang `InMemoryOAuthStorage`.
- [x] **T015** [US1][US2][US4] Cập nhật `BookingHotel/angular/src/app/auth/services/auth-proxy.service.ts` bổ sung `refresh()` (`POST /api/app/auth/refresh`, `withCredentials: true`) và `logout(revokeAllSessions?)` (`POST /api/app/auth/logout`, `withCredentials: true`), đồng thời đảm bảo các hàm login gửi kèm `withCredentials: true`.
- [x] **T016** [US1][US2][US4] Cập nhật `BookingHotel/angular/src/app/auth/services/custom-auth.service.ts`:
  - Chuyển toàn bộ lưu trữ `access_token` / `expires_at` sang bộ nhớ RAM (`InMemoryOAuthStorage`), cung cấp `setAccessToken(token, expiresIn)` và `clearMemorySession()`.
  - Trong `init()`: dọn sạch mọi khóa `access_token`/`expires_at` cũ trong `localStorage` và thực hiện 1 lần `trySilentRefresh()` gọi `POST /api/app/auth/refresh` để khôi phục phiên khi nhấn `F5` (im lặng nếu `401`).
  - Trong `logout()`: gọi `POST /api/app/auth/logout`, dọn RAM, xóa `__tenant` cookie, làm mới `ConfigStateService` và điều hướng về `/`.
- [x] **T017** [US2] Nâng cấp `BookingHotel/angular/src/app/auth/services/auth-header.interceptor.ts`:
  - Đọc Access Token từ `CustomAuthService.getAccessToken()` (RAM) thay vì `localStorage`.
  - Gắn `withCredentials: true` cho mọi request tới `/api/app/auth/`.
  - Xếp hàng các lỗi `401 Unauthorized` đồng thời qua `isRefreshing` + `BehaviorSubject<string | null>` để chỉ phát **1** request `/refresh` duy nhất, sau đó replay toàn bộ request đang chờ với Access Token mới (chặn lặp trên `/api/app/auth/*` và request đã retry); nếu refresh thất bại thì gọi `clearMemorySession()` và điều hướng `/auth/login` khi cần.
- [x] **T018** [US1] Cập nhật các component đăng nhập/đổi mật khẩu (`login.component.ts`, `change-password.component.ts`, v.v.) và quét toàn bộ `angular/src/app/` để thay thế mọi `localStorage.setItem('access_token', ...)` / `localStorage.getItem('access_token')` sang `CustomAuthService`, sau đó chạy `npm run sync:i18n`.

---

## Pha 4 — Kiểm Thử Tự Động & Cổng Kiểm Chứng (`US5`)

- [x] **T019** [US5] Viết Backend Unit & Integration Tests:
  - `BookingHotel/test/BookingHotel.Domain.Tests/Identity/RefreshTokenDomainServiceTests.cs`: kiểm chứng SHA-256 hash, cấp token 24h / 15d, quay vòng, reuse detection thu hồi cả family, token hết hạn, thu hồi theo user.
  - `BookingHotel/test/BookingHotel.Application.Tests/Auth/AuthRefreshTokenAppServiceTests.cs` & `BookingHotel/test/BookingHotel.EntityFrameworkCore.Tests/EntityFrameworkCore/Applications/Auth/EfCoreAuthRefreshTokenAppServiceTests.cs`: kiểm chứng end-to-end Login → Refresh Rotation → Reuse Detection `401` → Logout `401` → ChangePassword revoke all → Inactive user bị chặn refresh.
- [x] **T020** [US5] Viết Angular Vitest Unit Tests (`custom-auth.service.spec.ts`, `auth-header.interceptor.spec.ts`) kiểm chứng không ghi `localStorage`, xếp hàng 3 request `401` chỉ gọi 1 lần `/refresh` và replay thành công, xử lý refresh thất bại không vòng lặp; chạy toàn bộ verification gates (`dotnet build`, `dotnet test`, `npm test`, `npx ngc --noEmit`), khởi động lại `BookingHotel.HttpApi.Host` và cập nhật `docs/roadmap.md`.
