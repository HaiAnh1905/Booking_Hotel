# Hợp Đồng API: Receptionist / Frontdesk Profile (`RM-035`)

**Base Route:** `/api/app/frontdesk/profile`  
**Authorization:** `[Authorize(Roles = "Receptionist,HotelManager,TenantAdmin,SystemAdmin,admin")]` (khớp `receptionistGuard`) — danh tính luôn lấy từ `CurrentUser.GetId()`.

| Method | Endpoint | Mô tả |
| --- | --- | --- |
| `GET` | `/api/app/frontdesk/profile` | Lấy `FrontdeskProfileDto` (thông tin cá nhân, vai trò, Tenant, 1 cơ sở quầy trực cố định chỉ đọc, 3 KPI tác nghiệp thật) |
| `PUT` | `/api/app/frontdesk/profile` | Cập nhật `FirstName`, `LastName`, `PhoneNumber`, `DateOfBirth` (18–120 tuổi, `StringLength(32)` chuẩn hóa `yyyy-MM-dd`), `Gender`, `Address` (bỏ qua Email & trường hệ thống/tổ chức) |
| `POST` | `/api/app/frontdesk/profile/avatar` | Upload avatar (`multipart/form-data`, field `file`, JPG/PNG/WebP ≤ 2MB, kiểm tra magic bytes) |
| `DELETE` | `/api/app/frontdesk/profile/avatar` | Xóa avatar hiện tại (dọn tệp vật lý cũ) |
| `GET` | `/api/app/frontdesk/profile/avatar/{fileName}` | Phục vụ tệp ảnh avatar (`[AllowAnonymous]`, trả `PhysicalFile` từ `App_Data/avatars`, chống path traversal, cache 24h) |
| `POST` | `/api/app/frontdesk/profile/security/change-password` | Đổi mật khẩu + giữ phiên hiện tại + tự thu hồi phiên các thiết bị khác (`RevokedReason = "PasswordChanged"`) |
| `GET` | `/api/app/frontdesk/profile/security/sessions` | Danh sách `ActiveSessionDto` đang hoạt động (nhóm theo `TokenFamilyId`) |
| `POST` | `/api/app/frontdesk/profile/security/sessions/{tokenFamilyId}/revoke` | Thu hồi 1 phiên cụ thể thuộc `CurrentUser.GetId()` |
| `POST` | `/api/app/frontdesk/profile/security/logout-all` | Thu hồi toàn bộ phiên của `CurrentUser.GetId()` & xóa HttpOnly Refresh Token Cookie (`ClearRefreshToken()`) |
