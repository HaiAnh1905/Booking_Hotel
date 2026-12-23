# Hợp Đồng API: Customer Profile (`RM-032`)

**Base Route:** `/api/app/customer/profile`  
**Authorization:** `[Authorize]` — danh tính luôn lấy từ `CurrentUser.Id` (tuyệt đối không nhận `userId` từ client).

---

## 1. Tổng Quan & Thông Tin Cá Nhân

### `GET /api/app/customer/profile`
Trả về `CustomerProfileDto`:
```json
{
  "customerId": "guid",
  "avatarUrl": "/uploads/avatars/...",
  "firstName": "An",
  "lastName": "Nguyễn Văn",
  "fullName": "Nguyễn Văn An",
  "email": "an@example.com",
  "emailConfirmed": true,
  "phoneNumber": "0901234567",
  "phoneNumberConfirmed": true,
  "dateOfBirth": "1996-05-20",
  "gender": "Male",
  "nationality": "VN",
  "address": "123 Lê Lợi, Q1, TP.HCM",
  "creationTime": "2026-10-01T08:00:00Z",
  "isActive": true,
  "hasPassword": true,
  "isGoogleLinked": true,
  "googleEmail": "an@gmail.com",
  "loginMethods": ["Password", "Google"],
  "stats": {
    "totalBookings": 5,
    "completedBookings": 3,
    "activeBookings": 1,
    "totalStayedNights": 8
  }
}
```

### `PUT /api/app/customer/profile`
Request (`UpdateCustomerProfileDto`):
```json
{
  "firstName": "An",
  "lastName": "Nguyễn Văn",
  "dateOfBirth": "1996-05-20",
  "gender": "Male",
  "nationality": "VN",
  "address": "123 Lê Lợi, Q1, TP.HCM"
}
```
Response: `CustomerProfileDto` đã cập nhật.

### `POST /api/app/customer/profile/avatar`
- `multipart/form-data` với field `file` (`image/jpeg`, `image/png`, `image/webp`, ≤ 2MB).
- Response: `{ "avatarUrl": "/uploads/avatars/..." }`.

### `DELETE /api/app/customer/profile/avatar`
- Xóa ảnh đại diện hiện tại, trả về `204 No Content`.

---

## 2. Xác Minh Đổi Email & Số Điện Thoại (OTP)

### `POST /api/app/customer/profile/email/request-change`
- Body: `{ "newEmail": "new@example.com" }`
- Validate định dạng, khác email hiện tại, duy nhất toàn hệ thống, cooldown 60s → gửi OTP 6 số tới `newEmail`.
- Response (`RequestOtpResultDto`): `{ "expiresInSeconds": 600, "cooldownSeconds": 60, "deliveryChannel": "Email", "maskedDestination": "n***@example.com" }`.

### `POST /api/app/customer/profile/email/confirm-change`
- Body: `{ "newEmail": "new@example.com", "otpCode": "123456" }`
- Xác thực OTP (≤ 5 lần sai), cập nhật `Email` + `EmailConfirmed = true` + đồng bộ `UserName` nếu tài khoản dùng email làm username (`Q2`).
- Response: `CustomerProfileDto`.

### `POST /api/app/customer/profile/phone/request-change`
- Body: `{ "newPhoneNumber": "0912345678" }`
- Validate định dạng SĐT, cooldown 60s → phát OTP qua `IPhoneOtpSender` (`Q1`: SMS hoặc fallback Email + Dev log).
- Response (`RequestOtpResultDto`): `{ "expiresInSeconds": 600, "cooldownSeconds": 60, "deliveryChannel": "EmailFallback", "maskedDestination": "a***@example.com" }`.

### `POST /api/app/customer/profile/phone/confirm-change`
- Body: `{ "newPhoneNumber": "0912345678", "otpCode": "123456" }`
- Xác thực OTP (≤ 5 lần sai), cập nhật `PhoneNumber` + `PhoneNumberConfirmed = true`.
- Response: `CustomerProfileDto`.

---

## 3. Bảo Mật Tài Khoản

### `POST /api/app/customer/profile/security/change-password`
- Body (`CustomerChangePasswordDto`): `{ "currentPassword": "...", "newPassword": "...", "confirmPassword": "..." }` (`currentPassword` tùy chọn khi `HasPassword == false`).
- Đổi/đặt mật khẩu + tự động thu hồi toàn bộ phiên trên các thiết bị khác (`RevokedReason = "PasswordChanged"`, giữ phiên hiện tại theo `Q3`).
- Response: `{ "revokedOtherSessionsCount": 2 }`.

### `GET /api/app/customer/profile/security/sessions`
- Response: `List<ActiveSessionDto>`:
```json
[
  {
    "tokenFamilyId": "guid",
    "deviceName": "Chrome trên Windows",
    "userAgent": "Mozilla/5.0 ...",
    "ipAddress": "127.0.0.1",
    "createdAt": "2026-12-18T02:00:00Z",
    "expiresAt": "2026-12-25T02:00:00Z",
    "isCurrentSession": true
  }
]
```

### `POST /api/app/customer/profile/security/sessions/{tokenFamilyId}/revoke`
- Thu hồi 1 phiên cụ thể thuộc `CurrentUser.Id`.

### `POST /api/app/customer/profile/security/logout-all`
- Thu hồi toàn bộ `UserRefreshToken` của `CurrentUser.Id` (`RevokedReason = "LogoutAllDevices"`) và xóa HttpOnly Refresh Token Cookie hiện tại.

### `POST /api/app/customer/profile/security/google/link`
- Body: `{ "idToken": "..." }`
- Xác thực qua `IGoogleTokenValidator`, kiểm tra `GoogleId` chưa thuộc tài khoản khác, lưu `GoogleId` & `GoogleEmail`.
- Response: `CustomerProfileDto`.

### `POST /api/app/customer/profile/security/google/unlink`
- Chặn nếu `!HasPassword`; xóa `GoogleId` & `GoogleEmail`.
- Response: `CustomerProfileDto`.
