# Kế Hoạch Triển Khai Kỹ Thuật: Trang Hồ Sơ Cá Nhân Hotel Manager (RM-034)

**Nhánh / Thư mục:** `034-hotel-manager-profile`  
**Ngày tạo:** 2026-12-18  
**Spec:** [spec.md](./spec.md)  
**Trạng thái:** Ready for Tasks (`/speckit.tasks RM-034`)  
**Database Migrations:** **0**

---

## 1. Kiến Trúc & Quyết Định Kỹ Thuật

### 1.1. Tái Sử Dụng 100% Hạ Tầng Hiện Có (0 EF Core Migration)
- **Thông tin cá nhân**: tái sử dụng `IdentityUser` (`Name`, `Surname`, `UserName`, `Email`, `PhoneNumber`, `CreationTime`, `IsActive`) và các `ExtraProperties` đã đăng ký ở `RM-032` (`AvatarUrl`, `DateOfBirth`, `Gender`, `Address`).
- **Lưu trữ Avatar**: tái sử dụng `CustomerAvatarConsts.GetAvatarsDirectoryPath()` (`App_Data/avatars`) và phục vụ ảnh qua `/api/app/manager/profile/avatar/{fileName}` (`[AllowAnonymous]`) với định dạng JPG/PNG/WebP ≤ 2MB + kiểm tra magic bytes (tự dọn ảnh cũ khi thay/xóa).
- **Phạm vi công việc chỉ đọc**:
  - `TenantName`: đọc từ `CurrentTenant.Name` (hoặc `ITenantRepository` / `ITenantStore`).
  - `Roles`: đọc từ `_userManager.GetRolesAsync(user)`.
  - `AssignedHotels`: truy vấn `UserHotelAssignment` theo `UserId == CurrentUser.Id` kết hợp bảng `Hotel` (tên, mã, thành phố, địa chỉ, trạng thái `IsActive`).
- **Thống kê tác nghiệp thật (100% Backend-Authoritative)**:
  - `AssignedHotelsCount`: số cơ sở `UserHotelAssignment` của `CurrentUser.Id`.
  - `ReviewedApprovalsCount`: số `OperationalApprovalTicket` có `ReviewedByManagerId == CurrentUser.Id` và `Status` ∈ `{Approved, Rejected}`.
  - `HandledClosuresCount`: số `RoomClosure` có `CreatorId == CurrentUser.Id || RecoveryConfirmedBy == CurrentUser.Id`.
- **Áp dụng đúng 3 quyết định Clarify (`Session 2026-12-18`)**:
  - **Q1**: `Email` công việc khóa chỉ đọc (bỏ qua mọi cố gắng ghi đè từ API); `PhoneNumber` cho phép Manager tự sửa trực tiếp (chuẩn hóa & validate 8–15 chữ số, không cần OTP).
  - **Q2**: **Không áp dụng khóa 30 ngày** cho cả cập nhật thông tin cá nhân và đổi mật khẩu (vẫn ghi `LastPasswordChangedAtUtc` mang tính tham khảo).
  - **Q3**: Giao diện **Operational Manager Console** — 2 cột hiện đại, điểm nhấn Đen `#000000` & Cyan `#00FFFF`, nền trắng `#FFFFFF`, đồng bộ hoàn toàn với các trang `/manager/*`.

### 1.2. Bảo Mật & Cô Lập Vai Trò
- `ManagerProfileAppService` gắn `[Authorize(Roles = "HotelManager")]` (cho phép cả nhân sự kiêm nhiệm `HotelManager + Receptionist`, chặn `Customer`, `Receptionist` thuần, chưa đăng nhập) và `[RemoteService(IsEnabled = false)]`.
- Danh tính luôn lấy duy nhất từ `CurrentUser.GetId()` (Zero IDOR).
- **Đổi mật khẩu**: xác thực `CurrentPassword` (nếu `HasPassword`), `NewPassword == ConfirmPassword`, sau khi thành công **giữ nguyên phiên hiện tại** và tự thu hồi toàn bộ phiên trên thiết bị khác (`RevokedReason = "PasswordChanged"`).
- **Active Sessions & Logout All Devices**: tái sử dụng `IUserRefreshTokenRepository`, `RefreshTokenDomainService`, `IRefreshTokenCookieService.ClearRefreshToken()`, và `UserAgentParser.ToFriendlyDeviceName(...)` từ `RM-027` & `RM-032`.

---

## 2. Cấu Trúc Tệp Triển Khai

### 2.1. Backend (`BookingHotel/src/`)
| Layer | Tệp | Vai trò |
| --- | --- | --- |
| `Domain.Shared` | `Localization/BookingHotel/vi.json`, `en.json` | Bổ sung khóa `ManagerProfile:*` song ngữ VI/EN |
| `Application.Contracts` | `Manager/Profile/ManagerProfileDtos.cs` | `ManagerProfileDto`, `ManagerAssignedHotelDto`, `ManagerProfileStatsDto`, `UpdateManagerProfileDto`, tái sử dụng `UploadAvatarResultDto`, `CustomerChangePasswordDto`, `ChangePasswordResultDto`, `ActiveSessionDto` từ `BookingHotel.Profile` |
| `Application.Contracts` | `Manager/Profile/IManagerProfileAppService.cs` | Contract đầy đủ |
| `Application` | `Manager/Profile/ManagerProfileAppService.cs` | Nghiệp vụ Get, Update, Upload/Delete Avatar, ChangePassword, ActiveSessions, Revoke, LogoutAll |
| `HttpApi` | `Controllers/Manager/ManagerProfileController.cs` | REST Controller `/api/app/manager/profile/...` + `IFormFile` upload & phục vụ ảnh avatar |
| `EntityFrameworkCore.Tests` | `Manager/ManagerProfileAppServiceTests.cs` | Integration tests: Get + AssignedHotels + Stats, Update + tuổi 18–120 + khóa Email, ChangePassword + thu hồi phiên khác |

### 2.2. Frontend (`BookingHotel/angular/src/app/`)
| Tệp | Vai trò |
| --- | --- |
| `admin/services/manager/manager-profile.service.ts` | REST client tới `/api/app/manager/profile/...` + signal `profile()` chia sẻ cho `HotelManagerLayoutComponent` |
| `admin/manager/profile/manager-profile.component.ts` / `.html` / `.scss` | Trang `/manager/profile` phong cách **Operational Manager Console** (Đen `#000000` / Cyan `#00FFFF`) với bố cục 2 cột: Cột trái (Identity Card + Avatar upload/xóa + 3 KPI thật + Vai trò/Tenant + Danh sách cơ sở phụ trách có nút **Chuyển làm việc**), Cột phải (Tabs: **Thông tin cá nhân** & **Bảo mật & Phiên đăng nhập**) |
| `admin/manager/manager.routes.ts` | Đăng ký route `profile` (và alias `manager/profile`) |
| `admin/manager/hotel-manager-layout/hotel-manager-layout.component.ts` / `.html` / `.scss` | Tải `managerProfileService.getProfile()` khi đăng nhập, hiển thị Avatar thật trên Topbar, thêm mục **Hồ sơ cá nhân (`/manager/profile`)** vào menu dropdown Topbar, clear profile khi `logout()` |
| `shared/localization/fallback-localizations.ts` | Chạy `npm run sync:i18n` |

---

## 3. Kiểm Tra Hiến Pháp Dự Án

- [x] **Zero Mock Data**: 3 KPI & danh sách cơ sở phụ trách & danh sách phiên 100% dữ liệu thật từ Backend.
- [x] **Backend-Authoritative & Role Isolation**: `[Authorize(Roles = "HotelManager")]` + `CurrentUser.GetId()`.
- [x] **Zero Native Controls**: Dùng `<bh-date-input>`, `<bh-searchable-select>`, `<bh-modal>`.
- [x] **Theme Operational Manager Console**: Đen `#000000`, Cyan `#00FFFF`, Trắng `#FFFFFF`.
- [x] **Song ngữ VI/EN**: Đồng bộ 100% khóa `ManagerProfile:*` qua `sync:i18n`.
