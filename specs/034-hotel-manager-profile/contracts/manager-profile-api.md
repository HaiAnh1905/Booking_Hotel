# Hợp Đồng API: Hotel Manager Profile (`RM-034`)

**Base Route:** `/api/app/manager/profile`  
**Authorization:** `[Authorize(Roles = "HotelManager")]` — danh tính luôn lấy từ `CurrentUser.Id`.

| Method | Endpoint | Mô tả |
| --- | --- | --- |
| `GET` | `/api/app/manager/profile` | Lấy `ManagerProfileDto` (thông tin cá nhân, vai trò, Tenant, danh sách cơ sở phụ trách, 3 KPI vận hành) |
| `PUT` | `/api/app/manager/profile` | Cập nhật `FirstName`, `LastName`, `PhoneNumber`, `DateOfBirth` (18–120 tuổi), `Gender`, `Address` (bỏ qua Email & trường hệ thống) |
| `POST` | `/api/app/manager/profile/avatar` | Upload avatar (`multipart/form-data`, field `file`, JPG/PNG/WebP ≤ 2MB) |
| `DELETE` | `/api/app/manager/profile/avatar` | Xóa avatar hiện tại |
| `GET` | `/api/app/manager/profile/avatar/{fileName}` | Phục vụ tệp ảnh avatar (`[AllowAnonymous]`, cache 24h) |
| `POST` | `/api/app/manager/profile/security/change-password` | Đổi mật khẩu + tự thu hồi phiên các thiết bị khác (`RevokedReason = "PasswordChanged"`) |
| `GET` | `/api/app/manager/profile/security/sessions` | Danh sách `ActiveSessionDto` đang hoạt động (nhóm theo `TokenFamilyId`) |
| `POST` | `/api/app/manager/profile/security/sessions/{tokenFamilyId}/revoke` | Thu hồi 1 phiên cụ thể thuộc `CurrentUser.Id` |
| `POST` | `/api/app/manager/profile/security/logout-all` | Thu hồi toàn bộ phiên của `CurrentUser.Id` & xóa HttpOnly Refresh Token Cookie |
