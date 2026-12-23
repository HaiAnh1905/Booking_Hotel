# Danh Sách Công Việc (Tasks): Trang Hồ Sơ Cá Nhân Khách Hàng (RM-032)

**Feature:** `032-customer-profile`  
**Plan:** [plan.md](./plan.md) | **Spec:** [spec.md](./spec.md) | **Contracts:** [customer-profile-api.md](./contracts/customer-profile-api.md)  
**Database Migrations:** **0**

---

## Phase 1 — Domain.Shared & Contracts (Foundation)

- [x] **T001** [P] Bổ sung 6 hằng ExtraProperty (`AvatarUrlProperty`, `DateOfBirthProperty`, `GenderProperty`, `NationalityProperty`, `AddressProperty`, `GoogleEmailProperty`) vào `BookingHotel/src/BookingHotel.Domain.Shared/Identity/BookingHotelIdentityConsts.cs` và cấu hình tương ứng trên `IdentityUser` trong `BookingHotel/src/BookingHotel.Domain.Shared/BookingHotelModuleExtensionConfigurator.cs`.
- [x] **T002** [P] Tạo enum/hằng giới tính `BookingHotel/src/BookingHotel.Domain.Shared/Profile/CustomerGender.cs`.
- [x] **T003** [P] Tạo hợp đồng DTO & Interface dịch vụ:
  - `BookingHotel/src/BookingHotel.Application.Contracts/Profile/CustomerProfileDtos.cs` (`CustomerProfileDto`, `CustomerProfileStatsDto`, `UpdateCustomerProfileDto`, `UploadAvatarResultDto`, `RequestEmailChangeDto`, `ConfirmEmailChangeDto`, `RequestPhoneChangeDto`, `ConfirmPhoneChangeDto`, `RequestOtpResultDto`, `CustomerChangePasswordDto`, `ChangePasswordResultDto`, `ActiveSessionDto`, `LinkGoogleAccountDto`)
  - `BookingHotel/src/BookingHotel.Application.Contracts/Profile/ICustomerProfileAppService.cs`

---

## Phase 2 — Backend Application & HttpApi (Core Logic)

- [x] **T004** [P] Tạo các thành phần phụ trợ trong `BookingHotel/src/BookingHotel.Application/Profile/`:
  - `ProfileVerificationOtpCacheItem.cs` (lưu hash OTP, TTL 10 phút, `AttemptCount`, `LastSentAtUtc`)
  - `IPhoneOtpSender.cs` & `FallbackPhoneOtpSender.cs` (`Q1`: trừu tượng hóa SMS Gateway, fallback gửi OTP qua Email đã xác minh + log Dev ở Local)
  - `UserAgentParser.cs` (phân tích `UserAgent` thành nhãn thiết bị/trình duyệt dễ đọc)
- [x] **T005** Triển khai `BookingHotel/src/BookingHotel.Application/Profile/CustomerProfileAppService.cs` (phụ thuộc T001–T004):
  - `GetAsync`: đọc thông tin từ `CurrentUser.Id`, đọc trạng thái Google (`GoogleIdProperty`, `GoogleEmailProperty`), `HasPassword`, `LoginMethods`, và truy vấn thống kê thật từ `Booking` (`TotalBookings`, `CompletedBookings`, `ActiveBookings`, `TotalStayedNights`) với `DataFilter.Disable<IMultiTenant>()` có kiểm soát theo `b.GuestId == currentUserId`.
  - `UpdateAsync`: cập nhật `FirstName`, `LastName`, `DateOfBirth`, `Gender`, `Nationality`, `Address` kèm validation (khóa cứng trường hệ thống).
  - `UploadAvatarAsync` & `DeleteAvatarAsync`: kiểm tra MIME (`jpeg`/`png`/`webp`) & dung lượng ≤ 2MB, lưu tại `wwwroot/uploads/avatars/{userId}_{guid}{ext}`, dọn ảnh cũ.
  - `RequestEmailChangeAsync` & `ConfirmEmailChangeAsync`: kiểm tra trùng email toàn hệ thống, cooldown 60s, gửi OTP tới email mới, xác minh (≤ 5 lần sai), cập nhật `Email` + `EmailConfirmed = true` + đồng bộ `UserName` theo email mới (`Q2`).
  - `RequestPhoneChangeAsync` & `ConfirmPhoneChangeAsync`: kiểm tra định dạng SĐT, cooldown 60s, gửi OTP qua `IPhoneOtpSender` (`Q1`), xác minh (≤ 5 lần sai), cập nhật `PhoneNumber` + `PhoneNumberConfirmed = true`.
  - `ChangePasswordAsync`: hỗ trợ cả đổi mật khẩu (`HasPassword == true`) và đặt mật khẩu lần đầu cho tài khoản Google (`HasPassword == false`), sau đó giữ nguyên phiên hiện tại và tự động thu hồi toàn bộ phiên trên thiết bị khác (`RevokedReason = "PasswordChanged"`, `Q3`).
  - `GetActiveSessionsAsync`, `RevokeSessionAsync`, `LogoutAllDevicesAsync`: truy vấn/thu hồi `UserRefreshToken` (`RM-027`), nhận diện `IsCurrentSession` qua `IRefreshTokenCookieService`, xóa cookie khi Logout All.
  - `LinkGoogleAsync` & `UnlinkGoogleAsync`: xác thực `IdToken` qua `IGoogleTokenValidator`, chặn trùng `GoogleId`, chặn hủy liên kết nếu tài khoản chưa có mật khẩu (`!HasPassword`).
- [x] **T006** Tạo REST Controller `BookingHotel/src/BookingHotel.HttpApi/Controllers/Profile/CustomerProfileController.cs` (`/api/app/customer/profile/...`) bao gồm `[HttpPost("avatar")]` nhận `IFormFile` chuyển sang `RemoteStreamContent` (phụ thuộc T005).

---

## Phase 3 — Localization (Song Ngữ VI/EN)

- [x] **T007** [P] Bổ sung toàn bộ khóa `Profile:*` đồng bộ giữa:
  - `BookingHotel/src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json`
  - `BookingHotel/src/BookingHotel.Domain.Shared/Localization/BookingHotel/en.json`
  - `BookingHotel/angular/src/app/shared/i18n/fallback-localizations.ts`

---

## Phase 4 — Frontend Angular (`/profile`, Header & Checkout Integration)

- [x] **T008** [P] Tạo `BookingHotel/angular/src/app/public/services/customer-profile.service.ts`:
  - Toàn bộ phương thức REST tới `/api/app/customer/profile/...` (bao gồm `FormData` upload avatar).
  - Signal trạng thái `profile()` chia sẻ để cập nhật tức thì Avatar & Họ tên lên Header và `/booking-checkout`.
- [x] **T009** Xây dựng trang Hồ sơ cá nhân Khách hàng `BookingHotel/angular/src/app/public/profile/` (`customer-profile.component.ts`, `.html`, `.scss`) theo đúng Concept Khách hàng (`#990000` / `#000000` / `#FFFFFF`), 0 native `<select>` / `<input type="date">` (phụ thuộc T007, T008):
  - **Tổng quan hồ sơ**: Hero Card (Avatar + Upload/Xóa ảnh, Họ tên, Email + badge xác minh, SĐT + badge xác minh, Ngày tham gia, Badge Active/Inactive, Customer ID chỉ đọc) + 4 thẻ thống kê thật (`TotalBookings`, `CompletedBookings`, `ActiveBookings`, `TotalStayedNights`) + lối tắt `/my-bookings` & `/notifications`.
  - **Tab Thông tin cá nhân**: Form chỉnh sửa `FirstName`, `LastName`, `DateOfBirth` (`<bh-date-input>`), `Gender` (`<bh-searchable-select>`), `Nationality` (`<bh-searchable-select>`), `Address`; nút mở Modal **Đổi Email (có xác minh OTP + đếm ngược resend 60s)** và Modal **Đổi Số điện thoại (có xác minh OTP + thông báo kênh nhận OTP)**.
  - **Tab Bảo mật**:
    - Form **Đổi mật khẩu** (hoặc **Thiết lập mật khẩu lần đầu** nếu tài khoản Google chưa có mật khẩu) + nút **Quên mật khẩu?** nối luồng `RM-001`.
    - Khu vực **Phương thức đăng nhập & Liên kết Google**: hiển thị phương thức hiện tại, trạng thái đã/chưa liên kết Google, nút **Liên kết Google** (tích hợp Google Identity Services) & **Hủy liên kết Google** (disabled kèm giải thích nếu chưa có mật khẩu).
    - Khu vực **Phiên đăng nhập hoạt động (`Active Sessions`)**: danh sách thiết bị, IP, thời gian đăng nhập, nhãn **Phiên hiện tại**, nút **Đăng xuất phiên này** cho từng phiên khác, và nút **Đăng xuất khỏi tất cả thiết bị** (có modal xác nhận).
- [x] **T010** Đăng ký route `/profile` (gắn `authGuard`) trong cấu hình routing Angular và gắn lối tắt **Hồ sơ cá nhân (`/profile`)** + hiển thị Avatar vào menu người dùng trên Header Khách hàng (`PublicLayoutComponent` / `CustomerHeaderComponent`).
- [x] **T011** Tích hợp tự động điền thông tin liên hệ (`guestFullName`, `guestEmail`, `guestPhone`) từ `CustomerProfileService` vào `BookingHotel/angular/src/app/public/booking/booking-checkout/booking-checkout.component.ts` khi khách đã đăng nhập (nếu khách chưa sửa tay).

---

## Phase 5 — Kiểm Thử Tự Động & Nghiệm Thu (Verification)

- [x] **T012** Viết bộ unit/integration tests Backend `BookingHotel/test/BookingHotel.Application.Tests/Profile/CustomerProfileAppServiceTests.cs` kiểm chứng:
  - Đọc hồ sơ & tính đúng 4 chỉ số thống kê lưu trú thật.
  - Cập nhật thông tin cá nhân, chặn ngày sinh tương lai, khóa trường hệ thống.
  - Đổi Email trùng bị từ chối; đổi Email hợp lệ + xác minh OTP cập nhật cả `Email` & `UserName` (`Q2`); nhập sai OTP > 5 lần bị vô hiệu hóa.
  - Đổi SĐT + xác minh OTP qua `IPhoneOtpSender` (`Q1`).
  - Đổi mật khẩu thu hồi phiên thiết bị khác và giữ phiên hiện tại (`Q3`); chặn Hủy liên kết Google khi chưa có mật khẩu.
- [x] **T013** Biên dịch kiểm tra Angular (`npx ngc -p tsconfig.app.json --noEmit` → 0 Errors), Backend (`dotnet build src/BookingHotel.HttpApi.Host/BookingHotel.HttpApi.Host.csproj --no-restore -nr:false -m:1` → 0 Errors, 0 Warnings), chạy test `CustomerProfileAppServiceTests`, khởi động lại `BookingHotel.HttpApi.Host`, và cập nhật trạng thái `RM-032` → `xong` trong `docs/roadmap.md`.
