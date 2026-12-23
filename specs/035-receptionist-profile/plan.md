# Kế Hoạch Triển Khai Kỹ Thuật: Trang Hồ Sơ Cá Nhân Receptionist (RM-035)

**Nhánh / Thư mục:** `035-receptionist-profile`  
**Ngày tạo:** 2026-12-18  
**Spec:** [spec.md](./spec.md)  
**Trạng thái:** Ready for Tasks (`/speckit.tasks RM-035`)  
**Database Migrations:** **0**

---

## 1. Kiến Trúc & Quyết Định Kỹ Thuật

### 1.1. Tái Sử Dụng 100% Hạ Tầng Hiện Có (0 EF Core Migration)
- **Thông tin cá nhân:** tái sử dụng `IdentityUser` (`Name`, `Surname`, `UserName`, `Email`, `PhoneNumber`, `CreationTime`, `IsActive`) và các `ExtraProperties` đã đăng ký ở `RM-032` (`AvatarUrl`, `DateOfBirth`, `Gender`, `Address`, `LastProfileUpdatedAtUtc`, `LastPasswordChangedAtUtc`).
- **Lưu trữ Avatar:** tái sử dụng `CustomerAvatarConsts.GetAvatarsDirectoryPath()` (`App_Data/avatars`) và phục vụ ảnh qua `GET /api/app/frontdesk/profile/avatar/{fileName}` (`[AllowAnonymous]`, trả `PhysicalFile` — bắt buộc do `.NET 10 MapAbpStaticAssets` không phục vụ file upload runtime). Định dạng `JPG/PNG/WebP` ≤ 2MB + kiểm tra magic bytes, tự dọn ảnh cũ khi thay/xóa.
- **Phạm vi công việc chỉ đọc (Cơ sở quầy trực cố định 1–1):**
  - `TenantName`: đọc từ `CurrentTenant.Name` (hoặc `ITenantStore` khi cần).
  - `Roles`: đọc từ `_userManager.GetRolesAsync(user)`.
  - `AssignedHotel` (duy nhất 1 đối tượng, nullable): truy vấn `UserHotelAssignment` có `UserId == CurrentUser.GetId() && IsActive`, sắp xếp ưu tiên `IsPrimary DESC`, sau đó `AssignedDate DESC`, lấy bản ghi đầu tiên kết hợp bảng `Hotel` (`Id`, `Name`, `Code`, `City`, `Address`, `IsOperating = hotel.Status == HotelStatus.Operating`). **Không trả danh sách đa chi nhánh, không cung cấp API/nút chuyển cơ sở.**
- **Thống kê tác nghiệp thật (100% Backend-Authoritative, lọc theo `CurrentTenant.Id`):**
  - `HandledStayOperationsCount`: số `StayOperationAuditLog` có `ActorUserId == CurrentUser.GetId()`.
  - `SubmittedApprovalsCount`: số `OperationalApprovalTicket` có `RequestedByStaffId == CurrentUser.GetId()`.
  - `RecordedPaymentsCount`: số `PaymentTransaction` có `ProcessedByUserId == CurrentUser.GetId()`.
- **Áp dụng đúng 3 quyết định Clarify (`Session 2026-12-18`):**
  - **Q1:** `Email` công việc khóa chỉ đọc (bỏ qua mọi cố gắng ghi đè từ API); `PhoneNumber` cho phép Receptionist tự sửa trực tiếp (chuẩn hóa & validate 8–15 chữ số, không cần OTP).
  - **Q2:** **Không áp dụng khóa 30 ngày** cho cả cập nhật thông tin cá nhân và đổi mật khẩu (vẫn ghi `LastProfileUpdatedAtUtc` / `LastPasswordChangedAtUtc` mang tính tham khảo).
  - **Q3:** Hiển thị đủ **3 KPI tác nghiệp thật** + **nút Đăng xuất nhanh khi đổi ca** nổi bật ở thẻ Tổng quan/cột trái (đăng xuất ngay phiên máy quầy hiện tại về `/auth/login`, đồng thời giữ nút **Đăng xuất khỏi tất cả thiết bị** có modal xác nhận trong tab Bảo mật).

### 1.2. Bảo Mật & Cô Lập Vai Trò
- `FrontdeskProfileAppService` & `FrontdeskProfileController` gắn `[Authorize(Roles = "Receptionist,HotelManager,TenantAdmin,SystemAdmin,admin")]` (khớp 100% `receptionistGuard` trong `role-guards.ts` để tránh `403` khi nhân sự kiêm nhiệm/Manager/Admin mở `/frontdesk/profile`; chặn tuyệt đối `Customer` và chưa đăng nhập). `FrontdeskProfileAppService` gắn `[RemoteService(IsEnabled = false)]`.
- Riêng `GET /api/app/frontdesk/profile/avatar/{fileName}` gắn `[AllowAnonymous]` (chống path traversal bằng `Path.GetFileName` + kiểm tra whitelist phần mở rộng).
- Danh tính luôn lấy duy nhất từ `CurrentUser.GetId()` (Zero IDOR).
- **Validation ngày sinh:** `UpdateFrontdeskProfileDto.DateOfBirth` dùng `[StringLength(32)]`, chuẩn hóa `split('T')[0]` về `yyyy-MM-dd`, kiểm tra độ tuổi **18–120 tuổi** ở cả Frontend (cảnh báo đỏ inline + disable nút Lưu) lẫn Backend.
- **Đổi mật khẩu:** xác thực `CurrentPassword` (nếu `HasPassword`), `NewPassword == ConfirmPassword`, sau khi thành công **giữ nguyên phiên hiện tại** và tự thu hồi toàn bộ phiên trên thiết bị khác (`RevokedReason = "PasswordChanged"`).
- **Active Sessions & Logout All Devices:** tái sử dụng `IUserRefreshTokenRepository`, `RefreshTokenDomainService`, `IRefreshTokenCookieService.ClearRefreshToken()`, và `UserAgentParser.ToFriendlyDeviceName(...)` từ `RM-027` & `RM-032`.

---

## 2. Cấu Trúc Tệp Triển Khai

### 2.1. Backend (`BookingHotel/`)
| Layer | Tệp | Vai trò |
| --- | --- | --- |
| `Domain.Shared` | `src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json`, `en.json` | Bổ sung khóa `FrontdeskProfile:*` song ngữ VI/EN |
| `Application.Contracts` | `src/BookingHotel.Application.Contracts/Frontdesk/Profile/FrontdeskProfileDtos.cs` | `FrontdeskProfileDto`, `FrontdeskAssignedHotelDto`, `FrontdeskProfileStatsDto`, `UpdateFrontdeskProfileDto`; tái sử dụng `UploadAvatarResultDto`, `CustomerChangePasswordDto`, `ChangePasswordResultDto`, `ActiveSessionDto` từ `BookingHotel.Profile` |
| `Application.Contracts` | `src/BookingHotel.Application.Contracts/Frontdesk/Profile/IFrontdeskProfileAppService.cs` | Contract đầy đủ |
| `Application` | `src/BookingHotel.Application/Frontdesk/Profile/FrontdeskProfileAppService.cs` | Nghiệp vụ Get, Update, Upload/Delete Avatar, ChangePassword, ActiveSessions, Revoke, LogoutAll |
| `HttpApi` | `src/BookingHotel.HttpApi/Controllers/Frontdesk/FrontdeskProfileController.cs` | REST Controller `/api/app/frontdesk/profile/...` + `IFormFile` upload & phục vụ ảnh avatar |
| `EntityFrameworkCore.Tests` | `test/BookingHotel.EntityFrameworkCore.Tests/Frontdesk/FrontdeskProfileAppServiceTests.cs` | Integration tests: Get + AssignedHotel đơn (1–1, ưu tiên `IsPrimary`) + 3 KPI thật, Update + tuổi 18–120 + khóa Email, ChangePassword + thu hồi phiên thiết bị khác |

### 2.2. Frontend (`BookingHotel/angular/src/app/`)
| Tệp | Vai trò |
| --- | --- |
| `admin/services/frontdesk/frontdesk-profile.service.ts` | REST client tới `/api/app/frontdesk/profile/...` + signal `profile()` chia sẻ cho `ReceptionistLayoutComponent` (kèm `loadProfile()` & `clear()`) |
| `admin/frontdesk/profile/frontdesk-profile.component.ts` / `.html` / `.scss` | Trang `/frontdesk/profile` chuẩn Concept **Frontdesk Speed** (`#99FF99` / `#808080` / `#000000` / `#FFFFFF`), bố cục 2 cột: Cột trái (Identity Card + Avatar upload/xóa + 3 KPI tác nghiệp thật + Vai trò/Tenant + Thẻ cơ sở quầy trực cố định 1–1 chỉ đọc + nút **Đăng xuất nhanh đổi ca**), Cột phải (Tabs: **Thông tin cá nhân** & **Bảo mật & Phiên đăng nhập**) |
| `admin/frontdesk/frontdesk.routes.ts` | Đăng ký route `profile` (lazy load `FrontdeskProfileComponent`) và alias `frontdesk/profile` |
| `admin/frontdesk/receptionist-layout/receptionist-layout.component.ts` / `.html` / `.scss` | Gọi `frontdeskProfileService.loadProfile()` trong `ngOnInit()` (trước `return` sớm của `assignedHotels()`), hiển thị Avatar thật & tên đồng bộ trên Topbar, thêm mục **Hồ sơ cá nhân (`/frontdesk/profile`)** vào dropdown Topbar, gọi `frontdeskProfileService.clear()` khi `logout()` |
| `shared/localization/fallback-localizations.ts` | Tự động sinh bằng `npm run sync:i18n` (không sửa tay) |

---

## 3. Kiểm Tra Hiến Pháp Dự Án

- [x] **Zero Mock Data:** 3 KPI (`StayOperationAuditLog`, `OperationalApprovalTicket`, `PaymentTransaction`), cơ sở quầy trực cố định và danh sách phiên 100% dữ liệu thật từ Backend.
- [x] **Backend-Authoritative & Role Isolation:** `[Authorize(Roles = "Receptionist,HotelManager,TenantAdmin,SystemAdmin,admin")]` (đồng bộ `receptionistGuard`) + `CurrentUser.GetId()`.
- [x] **Zero Native Controls:** Dùng `<bh-date-input>`, `<bh-searchable-select>`, `<bh-modal>`.
- [x] **Theme Frontdesk Speed:** Xanh lá `#99FF99`, Xám `#808080`, Đen `#000000`, Trắng `#FFFFFF`; FontAwesome Free (`fa-circle-check`, `fa-shield-halved`, `fa-right-from-bracket`).
- [x] **Song ngữ VI/EN:** Đồng bộ 100% khóa `FrontdeskProfile:*` qua `npm run sync:i18n`.
- [x] **Build & Verify (tuần tự trên Windows):** Chạy `npx ngc -p tsconfig.app.json --noEmit` và `dotnet build ... --no-restore -nr:false -m:1 -p:UseSharedCompilation=false` tuần tự (không chạy song song để tránh OOM), sau đó chạy `FrontdeskProfileAppServiceTests`.
