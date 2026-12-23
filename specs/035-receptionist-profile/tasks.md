# Danh Sách Công Việc (Tasks): Trang Hồ Sơ Cá Nhân Receptionist (RM-035)

**Feature:** `035-receptionist-profile`  
**Plan:** [plan.md](./plan.md) | **Spec:** [spec.md](./spec.md) | **Contracts:** [frontdesk-profile-api.md](./contracts/frontdesk-profile-api.md)  
**Database Migrations:** **0**

---

## Phase 1 — Contracts & Localization

- [x] **T001** [P] Tạo `BookingHotel/src/BookingHotel.Application.Contracts/Frontdesk/Profile/FrontdeskProfileDtos.cs` (`FrontdeskProfileDto`, `FrontdeskAssignedHotelDto`, `FrontdeskProfileStatsDto`, `UpdateFrontdeskProfileDto` với `DateOfBirth` `[StringLength(32)]`) và `IFrontdeskProfileAppService.cs` (tái sử dụng `UploadAvatarResultDto`, `CustomerChangePasswordDto`, `ChangePasswordResultDto`, `ActiveSessionDto` từ `BookingHotel.Profile`).
- [x] **T002** [P] Bổ sung toàn bộ khóa `FrontdeskProfile:*` song ngữ VI/EN vào `vi.json`, `en.json` và chạy `npm run sync:i18n` để tái tạo `fallback-localizations.ts`.

---

## Phase 2 — Backend Application & HttpApi

- [x] **T003** Triển khai `BookingHotel/src/BookingHotel.Application/Frontdesk/Profile/FrontdeskProfileAppService.cs` (`[Authorize(Roles = "Receptionist,HotelManager,TenantAdmin,SystemAdmin,admin")]`, `[RemoteService(IsEnabled = false)]`):
  - `GetAsync`: đọc thông tin từ `CurrentUser.GetId()`, `TenantName`, `Roles`, duy nhất **1** cơ sở quầy trực cố định từ `UserHotelAssignment` (`IsActive`, ưu tiên `IsPrimary DESC, AssignedDate DESC`) + `Hotel` (`IsOperating = Status == HotelStatus.Operating`), và 3 chỉ số thật (`HandledStayOperationsCount` từ `StayOperationAuditLog.ActorUserId`, `SubmittedApprovalsCount` từ `OperationalApprovalTicket.RequestedByStaffId`, `RecordedPaymentsCount` từ `PaymentTransaction.ProcessedByUserId`).
  - `UpdateAsync`: cập nhật `FirstName`, `LastName`, `PhoneNumber` (sửa trực tiếp không OTP, `Q1`), `DateOfBirth` (chuẩn hóa `split('T')[0]`, 18–120 tuổi), `Gender`, `Address`; bỏ qua hoàn toàn Email & trường hệ thống/tổ chức; không khóa 30 ngày (`Q2`), lưu `LastProfileUpdatedAtUtc` tham khảo.
  - `UploadAvatarAsync` & `DeleteAvatarAsync`: kiểm tra MIME (`jpeg`/`png`/`webp`), dung lượng ≤ 2MB, magic bytes, lưu tại `CustomerAvatarConsts.GetAvatarsDirectoryPath()`, dọn ảnh cũ.
  - `ChangePasswordAsync`: đổi mật khẩu + giữ phiên hiện tại + tự thu hồi phiên thiết bị khác (`RevokedReason = "PasswordChanged"`), không khóa 30 ngày (`Q2`), lưu `LastPasswordChangedAtUtc` tham khảo.
  - `GetActiveSessionsAsync`, `RevokeSessionAsync`, `LogoutAllDevicesAsync`: tái sử dụng `IUserRefreshTokenRepository`, `RefreshTokenDomainService`, `IRefreshTokenCookieService.ClearRefreshToken()`, `UserAgentParser`.
- [x] **T004** Tạo `BookingHotel/src/BookingHotel.HttpApi/Controllers/Frontdesk/FrontdeskProfileController.cs` (`/api/app/frontdesk/profile/...`, `[Authorize(Roles = "Receptionist,HotelManager,TenantAdmin,SystemAdmin,admin")]`) bao gồm upload `IFormFile` và phục vụ tệp `GET avatar/{fileName}` (`[AllowAnonymous]`, chống path traversal).

---

## Phase 3 — Frontend Angular (`/frontdesk/profile` & Topbar Integration)

- [x] **T005** [P] Tạo `BookingHotel/angular/src/app/admin/services/frontdesk/frontdesk-profile.service.ts` (REST client tới `/api/app/frontdesk/profile/...` + signal `profile()` chia sẻ cho Topbar + `loadProfile()`, `clear()`, `resolveAvatarUrl()`).
- [x] **T006** Xây dựng `BookingHotel/angular/src/app/admin/frontdesk/profile/` (`frontdesk-profile.component.ts`, `.html`, `.scss`) theo phong cách **Frontdesk Speed** (2 cột hiện đại, Xanh lá `#99FF99` / Xám `#808080` / Đen `#000000` / Trắng `#FFFFFF`), 0 native `<select>` / `<input type="date">`:
  - **Cột trái**: Thẻ định danh (Avatar + Upload/Xóa nhanh, Họ tên, `UserName`, Email công việc, trạng thái Active/Inactive, chuỗi Tenant, badge vai trò), **3 thẻ KPI tác nghiệp thật** (*Thao tác lưu trú*, *Phiếu ngoại lệ đã gửi*, *Giao dịch thu tiền*), **Thẻ cơ sở quầy trực cố định 1–1 chỉ đọc** (không có nút chuyển cơ sở; hiển thị trạng thái trống nếu chưa gán), và **nút Đăng xuất nhanh khi đổi ca** nổi bật (`Q3`).
  - **Cột phải**: 2 tab **Thông tin cá nhân** (form sửa Họ/Tên/SĐT/Ngày sinh `<bh-date-input>` kèm cảnh báo đỏ inline `dobErrorKey` khi ngoài 18–120 tuổi & disable nút Lưu / Giới tính `<bh-searchable-select>` / Địa chỉ + ô chỉ đọc Email công việc / Tên đăng nhập / Mã nhân sự / Ngày tham gia) và **Bảo mật & Phiên đăng nhập** (Đổi mật khẩu kèm live password rules, danh sách **Active Sessions** + thu hồi từng phiên + **Đăng xuất khỏi tất cả thiết bị** có `<bh-modal>` xác nhận).
- [x] **T007** Đăng ký route `profile` (và alias `frontdesk/profile`) trong `BookingHotel/angular/src/app/admin/frontdesk/frontdesk.routes.ts`; cập nhật `ReceptionistLayoutComponent` (`.ts`, `.html`, `.scss`) để gọi `frontdeskProfileService.loadProfile()` trong `ngOnInit()` (trước nhánh `return` sớm của `assignedHotels()`), hiển thị Avatar thật & Tên mới nhất trên Topbar, thêm lối tắt **Hồ sơ cá nhân (`/frontdesk/profile`)** vào menu dropdown Topbar và gọi `frontdeskProfileService.clear()` khi `logout()`.

---

## Phase 4 — Kiểm Thử & Nghiệm Thu

- [x] **T008** Viết `BookingHotel/test/BookingHotel.EntityFrameworkCore.Tests/Frontdesk/FrontdeskProfileAppServiceTests.cs` kiểm chứng:
  - `GetAsync` trả đúng `AssignedHotel` duy nhất (ưu tiên `IsPrimary`, bỏ qua `IsActive = false`), `Roles`, và 3 KPI thật (`HandledStayOperationsCount`, `SubmittedApprovalsCount`, `RecordedPaymentsCount`).
  - `UpdateAsync` cập nhật SĐT/thông tin cá nhân, chặn tuổi < 18, không đổi Email công việc, và cho phép cập nhật liên tiếp (không khóa 30 ngày `Q2`).
  - `ChangePasswordAsync` thu hồi phiên thiết bị khác và giữ phiên hiện tại.
- [x] **T009** Kiểm chứng tuần tự (không chạy song song `ngc` & `dotnet build` để tránh OOM): chạy `npx ngc -p tsconfig.app.json --noEmit` (0 Errors), build `BookingHotel.HttpApi.Host` (`--no-restore -nr:false -m:1 -p:UseSharedCompilation=false`, 0 Errors/0 Warnings), chạy `FrontdeskProfileAppServiceTests`, khởi động lại `BookingHotel.HttpApi.Host`, đánh dấu `[x]` toàn bộ task và cập nhật `RM-035` → `xong` trong `docs/roadmap.md`.
