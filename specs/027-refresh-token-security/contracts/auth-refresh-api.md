# Hợp Đồng API (API Contracts): RM-027 Auth Refresh & Logout

## 1. Quy ước Cookie

- **Tên Cookie**: `bh_refresh_token`
- **Thuộc tính**:
  - `HttpOnly = true` (bắt buộc, JS không thể đọc)
  - `Secure = true` (mặc định; đọc từ `AuthServer:RefreshTokenCookieSecure`)
  - `SameSite`: đọc từ `AuthServer:RefreshTokenCookieSameSite` (`None` mặc định cho Development cross-origin, `Lax` cho Production)
  - `Path = "/api/app/auth"` (giới hạn phạm vi gửi Cookie chỉ tới các endpoint auth)
  - `Expires`: khớp `UserRefreshToken.ExpiresAt` (UTC) khi `IsRememberMe = true`; hoặc session/24h khi `IsRememberMe = false`.

## 2. Các Endpoint

### 2.1 `POST /api/app/auth/refresh`
- **Auth**: `[AllowAnonymous]` (xác thực bằng Cookie `bh_refresh_token`, yêu cầu `withCredentials: true` từ Angular).
- **Request Body**: Không bắt buộc (rỗng `{}`).
- **Response `200 OK`** (`LoginResultDto`):
  - `isSuccess: true`
  - `accessToken: "<new_jwt_15m>"`
  - `expiresIn: 900` (giây)
  - `tokenType: "Bearer"`
  - `shouldChangePassword: boolean`
  - **Header**: `Set-Cookie: bh_refresh_token=<new_raw_token>; HttpOnly; Secure; SameSite=...; Path=/api/app/auth; Expires=...`
- **Response `401 Unauthorized`**:
  - Thiếu Cookie, token không tồn tại, token đã hết hạn, tài khoản bị khóa/vô hiệu hóa, hoặc **phát hiện tái sử dụng (*Reuse Detection*)**.
  - **Header**: `Set-Cookie: bh_refresh_token=; expires=Thu, 01 Jan 1970 00:00:00 GMT; Path=/api/app/auth` (xóa sạch Cookie).

### 2.2 `POST /api/app/auth/logout`
- **Auth**: `[AllowAnonymous]` (cho phép đăng xuất sạch kể cả khi Access Token vừa hết hạn).
- **Request Body** (`LogoutInputDto`, tùy chọn):
  ```json
  {
    "revokeAllSessions": false
  }
  ```
- **Hành vi**:
  - Nếu có Cookie `bh_refresh_token` hợp lệ: thu hồi phiên hiện tại (`RevokedReason = "UserLogout"`), hoặc thu hồi toàn bộ phiên của `UserId` nếu `revokeAllSessions == true` (`RevokedReason = "LogoutAll"`).
  - Luôn gửi `Set-Cookie` xóa sạch `bh_refresh_token` ở trình duyệt.
- **Response `204 No Content`** (hoặc `200 OK`).

### 2.3 Các Endpoint Đăng nhập hiện có (Cập nhật)
- `POST /api/app/auth/login-with-email`
- `POST /api/app/auth/login-with-google`
- `POST /api/app/auth/complete-google-registration` (và các luồng đăng nhập trả `LoginResultDto`)
- **Thay đổi**: Khi `IsSuccess == true`, trả Access Token 15 phút (`expiresIn: 900`) và đồng thời phát hành Cookie `bh_refresh_token` (`HttpOnly`). Angular gọi với `withCredentials: true`.
