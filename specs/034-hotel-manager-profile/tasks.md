# Danh Sách Công Việc (Tasks): Trang Hồ Sơ Cá Nhân Hotel Manager (RM-034)

**Feature:** `034-hotel-manager-profile`  
**Plan:** [plan.md](./plan.md) | **Spec:** [spec.md](./spec.md) | **Contracts:** [manager-profile-api.md](./contracts/manager-profile-api.md)  
**Database Migrations:** **0**

---

## Phase 1 — Contracts & Localization

- [x] **T001** [P] Tạo `BookingHotel/src/BookingHotel.Application.Contracts/Manager/Profile/ManagerProfileDtos.cs` (`ManagerProfileDto`, `ManagerAssignedHotelDto`, `ManagerProfileStatsDto`, `UpdateManagerProfileDto`) và `IManagerProfileAppService.cs` (tái sử dụng `UploadAvatarResultDto`, `CustomerChangePasswordDto`, `ChangePasswordResultDto`, `ActiveSessionDto` từ `BookingHotel.Profile`).
- [x] **T002** [P] Bổ sung toàn bộ khóa `ManagerProfile:*` song ngữ VI/EN vào `vi.json`, `en.json` và chạy `npm run sync:i18n` để tái tạo `fallback-localizations.ts`.

---

## Phase 2 — Backend Application & HttpApi

- [x] **T003** Triển khai `BookingHotel/src/BookingHotel.Application/Manager/Profile/ManagerProfileAppService.cs` (`[Authorize(Roles = "HotelManager")]`, `[RemoteService(IsEnabled = false)]`):
  - `GetAsync`: đọc thông tin từ `CurrentUser.GetId()`, `TenantName`, `Roles`, danh sách cơ sở phụ trách từ `UserHotelAssignment` + `Hotel`, và 3 chỉ số thật (`AssignedHotelsCount`, `ReviewedApprovalsCount`, `HandledClosuresCount`).
  - `UpdateAsync`: cập nhật `FirstName`, `LastName`, `PhoneNumber` (sửa trực tiếp không OTP, `Q1`), `DateOfBirth` (18–120 tuổi), `Gender`, `Address`; bỏ qua hoàn toàn Email & trường hệ thống; không khóa 30 ngày (`Q2`).
  - `UploadAvatarAsync` & `DeleteAvatarAsync`: kiểm tra MIME (`jpeg`/`png`/`webp`), dung lượng ≤ 2MB, magic bytes, lưu tại `CustomerAvatarConsts.GetAvatarsDirectoryPath()`, dọn ảnh cũ.
  - `ChangePasswordAsync`: đổi mật khẩu + tự thu hồi phiên thiết bị khác (`RevokedReason = "PasswordChanged"`), không khóa 30 ngày (`Q2`), lưu `LastPasswordChangedAtUtc` tham khảo.
  - `GetActiveSessionsAsync`, `RevokeSessionAsync`, `LogoutAllDevicesAsync`: tái sử dụng `IUserRefreshTokenRepository`, `RefreshTokenDomainService`, `IRefreshTokenCookieService.ClearRefreshToken()`, `UserAgentParser`.
- [x] **T004** Tạo `BookingHotel/src/BookingHotel.HttpApi/Controllers/Manager/ManagerProfileController.cs` (`/api/app/manager/profile/...`) bao gồm upload `IFormFile` và phục vụ tệp `GET avatar/{fileName}` (`[AllowAnonymous]`).

---

## Phase 3 — Frontend Angular (`/manager/profile` & Topbar Integration)

- [x] **T005** [P] Tạo `BookingHotel/angular/src/app/admin/services/manager/manager-profile.service.ts` (REST client tới `/api/app/manager/profile/...` + signal `profile()` chia sẻ cho Topbar + `resolveAvatarUrl`).
- [x] **T006** Xây dựng `BookingHotel/angular/src/app/admin/manager/profile/` (`manager-profile.component.ts`, `.html`, `.scss`) theo phong cách **Operational Manager Console** (2 cột hiện đại, Đen `#000000` / Cyan `#00FFFF`, `Q3`), 0 native `<select>` / `<input type="date">`:
  - **Cột trái**: Thẻ định danh (Avatar + Upload/Xóa nhanh, Họ tên, `UserName`, Email công việc, trạng thái Active/Inactive, chuỗi Tenant, badge vai trò), **3 thẻ KPI thật** (*Cơ sở phụ trách*, *Phiếu đã duyệt/từ chối*, *Đợt đóng phòng đã xử lý*), và **Danh sách cơ sở khách sạn phụ trách** kèm nút **Chuyển làm việc** (`PropertyContextService.setActiveHotel`).
  - **Cột phải**: 2 tab **Thông tin cá nhân** (form sửa Họ/Tên/SĐT/Ngày sinh `<bh-date-input>`/Giới tính `<bh-searchable-select>`/Địa chỉ + ô chỉ đọc Email công việc / Tên đăng nhập / Mã nhân sự / Ngày tham gia) và **Bảo mật & Phiên đăng nhập** (Đổi mật khẩu kèm live password rules, danh sách **Active Sessions** + thu hồi từng phiên + **Đăng xuất khỏi tất cả thiết bị** có `<bh-modal>` xác nhận).
- [x] **T007** Đăng ký route `profile` (và alias `manager/profile`) trong `BookingHotel/angular/src/app/admin/manager/manager.routes.ts`; cập nhật `HotelManagerLayoutComponent` (`.ts`, `.html`, `.scss`) để tải `managerProfileService.getProfile()`, hiển thị Avatar & Tên mới nhất trên Topbar, thêm lối tắt **Hồ sơ cá nhân (`/manager/profile`)** vào menu dropdown Topbar và gọi `managerProfileService.clear()` khi `logout()`.

---

## Phase 4 — Kiểm Thử & Nghiệm Thu

- [x] **T008** Viết `BookingHotel/test/BookingHotel.EntityFrameworkCore.Tests/Manager/ManagerProfileAppServiceTests.cs` kiểm chứng:
  - `GetAsync` trả đúng `AssignedHotels`, `Roles`, và 3 KPI thật (`AssignedHotelsCount`, `ReviewedApprovalsCount`, `HandledClosuresCount`).
  - `UpdateAsync` cập nhật SĐT/thông tin cá nhân, chặn tuổi < 18, không đổi Email công việc, và cho phép cập nhật liên tiếp (không khóa 30 ngày `Q2`).
  - `ChangePasswordAsync` thu hồi phiên thiết bị khác và giữ phiên hiện tại.
- [x] **T009** Chạy `npx ngc -p tsconfig.app.json --noEmit` (0 Errors), build `BookingHotel.HttpApi.Host` (0 Errors, 0 Warnings), chạy `ManagerProfileAppServiceTests`, khởi động lại `BookingHotel.HttpApi.Host`, và cập nhật `RM-034` → `xong` trong `docs/roadmap.md`.
