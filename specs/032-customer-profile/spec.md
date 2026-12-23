# Đặc Tả Chức Năng: Trang Hồ Sơ Cá Nhân Khách Hàng (RM-032)

**Nhánh / Thư mục tính năng:** `032-customer-profile`  
**Ngày tạo:** 2026-12-18  
**Trạng thái:** Clarified — Ready for Planning  
**Mã Roadmap:** `RM-032`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Module:** Customer Portal (`CustomerProfile`, `Auth`, `Identity`)  
**Priority:** P1  
**Nguồn yêu cầu:** `/speckit.specify RM-032` (dựa trên `docs/roadmap.md#RM-032` và yêu cầu chi tiết 3 nhóm chức năng: Tổng quan hồ sơ, Thông tin cá nhân có xác minh Email/SĐT, và Bảo mật tài khoản & Phiên đăng nhập / Google)

---

## 1. Tổng quan (Overview)

### 1.1. Mục tiêu

Xây dựng trang **Hồ sơ cá nhân Khách hàng (`/profile`)** kế thừa thiết kế thương hiệu Khách hàng (`RM-004`, `RM-013` — Đỏ sẫm `#990000`, Đen `#000000`, Nền Trắng `#FFFFFF`), cung cấp một không gian tập trung, minh bạch và bảo mật để khách hàng đã đăng nhập quản lý toàn bộ thông tin cá nhân, phương thức liên hệ có xác minh và an toàn tài khoản:

1. **Tổng quan hồ sơ (Profile Overview)**:
   - Hiển thị thông tin cơ bản của khách hàng: **Ảnh đại diện (Avatar)**, **Họ và tên**, **Email**, **Số điện thoại**, **Ngày tham gia hệ thống (`CreationTime`)**, và **Trạng thái tài khoản (`Active` / `Inactive`)**.
   - Hiển thị 4 chỉ số thống kê lưu trú thật từ Backend (`Booking`):
     - **Tổng số booking** (`TotalBookings`)
     - **Số booking đã hoàn thành** (`CompletedBookings`)
     - **Số booking đang hoạt động** (`ActiveBookings`: gồm `PendingConfirmation`, `PendingPayment`, `Confirmed`, `CheckedIn`)
     - **Tổng số đêm đã lưu trú** (`TotalStayedNights`: tính trên các booking đã hoàn thành `Completed`)
   - Lối tắt điều hướng nhanh sang **Đơn đặt phòng của tôi (`/my-bookings`)** và **Thông báo (`/notifications`)**.
2. **Thông tin cá nhân (Personal Information)**:
   - Cho phép xem và chỉnh sửa các trường hồ sơ:
     - **Avatar**: Upload / thay đổi ảnh đại diện (hỗ trợ ảnh JPG/PNG/WebP, giới hạn dung lượng, cập nhật ngay trên Header & Hồ sơ).
     - **First Name** (Tên) & **Last Name** (Họ): Chỉnh sửa trực tiếp.
     - **Date of Birth** (Ngày sinh): Chỉnh sửa qua `<bh-date-input>` (không dùng native `<input type="date">`).
     - **Gender** (Giới tính): Chỉnh sửa qua `<bh-searchable-select>` (không dùng native `<select>`).
     - **Nationality** (Quốc tịch): Chỉnh sửa qua `<bh-searchable-select>` / danh sách chuẩn.
     - **Address** (Địa chỉ): Chỉnh sửa trực tiếp.
   - **Thay đổi Email có xác minh**:
     - Email phải **duy nhất** trên toàn hệ thống (không trùng bất kỳ tài khoản nào khác).
     - Khi khách yêu cầu đổi sang email mới, hệ thống gửi **mã xác minh (OTP)** tới email mới; chỉ sau khi khách nhập đúng mã xác minh còn hiệu lực thì email mới chính thức được cập nhật.
   - **Thay đổi Số điện thoại có xác minh OTP**:
     - Khi khách yêu cầu cập nhật hoặc đổi số điện thoại, hệ thống phát hành **mã OTP xác minh**; chỉ khi xác minh thành công thì số điện thoại mới được lưu và đánh dấu đã xác minh (`PhoneNumberConfirmed = true`).
   - **Khóa trường hệ thống**: Các trường định danh hệ thống như **Customer ID** (`UserId`) và **Ngày tham gia (`CreationTime`)** chỉ hiển thị ở chế độ đọc (*read-only*), tuyệt đối không cho phép khách hàng tự chỉnh sửa ở cả UI và Backend API.
3. **Bảo mật tài khoản (Account Security)**:
   - **Đổi mật khẩu (`Change Password`)**: Yêu cầu nhập **Mật khẩu hiện tại (`Current Password`)**, **Mật khẩu mới (`New Password`)**, và **Xác nhận mật khẩu mới (`Confirm Password`)**; kiểm tra chính sách mật khẩu mạnh chuẩn Identity (`RM-001`). Hỗ trợ trường hợp tài khoản đăng ký bằng Google chưa có mật khẩu (cho phép thiết lập mật khẩu lần đầu).
   - **Khôi phục mật khẩu (`Forgot Password`)**: Nút/lối tắt kích hoạt quy trình khôi phục mật khẩu qua email (tái sử dụng hạ tầng `RM-001`).
   - **Phiên đăng nhập hoạt động (`Active Sessions`)**: Liệt kê danh sách các phiên đăng nhập đang còn hiệu lực của khách hàng từ `UserRefreshToken` (`RM-027`), hiển thị tên thiết bị/trình duyệt (phân tích từ `UserAgent`), địa chỉ IP (`CreatedByIp`), thời gian đăng nhập (`CreatedAt`), thời hạn phiên (`ExpiresAt`) và gắn nhãn rõ **Phiên hiện tại**. Cho phép thu hồi từng phiên riêng lẻ.
   - **Đăng xuất khỏi tất cả thiết bị (`Logout All Devices`)**: Thu hồi toàn bộ `UserRefreshToken` đang hoạt động của khách hàng tại Backend và xóa cookie/phiên hiện tại, buộc đăng nhập lại trên tất cả thiết bị.
   - **Quản lý phương thức đăng nhập & Liên kết Google**:
     - Hiển thị rõ phương thức đăng nhập hiện tại của tài khoản (Email & Mật khẩu, Google, hoặc cả hai).
     - Hiển thị trạng thái **Đã liên kết Google** / **Chưa liên kết Google** (kèm email Google đã liên kết nếu có).
     - Cho phép **Liên kết tài khoản Google** (xác thực qua Google ID Token `GoogleTokenValidator` `RM-001`) hoặc **Hủy liên kết Google** (chỉ cho phép khi tài khoản đã thiết lập mật khẩu để tránh tự khóa tài khoản).

### 1.2. Phạm vi rõ ràng (Scope Boundaries)

- **Trong phạm vi (In-Scope):**
  - Mở rộng lưu trữ thuộc tính hồ sơ mở rộng của Khách hàng (`AvatarUrl`, `DateOfBirth`, `Gender`, `Nationality`, `Address`) gắn với `IdentityUser` (qua thực thể `CustomerProfile` hoặc `ExtraProperties` có cấu trúc — chốt tại giai đoạn Plan).
  - API Backend dành riêng cho Khách hàng (`CustomerProfileAppService` & `CustomerProfileController` tại `/api/app/customer/profile/...`), bảo vệ nghiêm ngặt theo `CurrentUser.Id` (không nhận `userId` từ client để tránh IDOR).
  - Các luồng xác minh OTP đổi Email, OTP đổi Số điện thoại (có thời hạn hết hạn, giới hạn số lần thử sai, chống spam gửi lại).
  - Luồng upload/xóa ảnh đại diện (lưu trữ an toàn trong hệ thống tệp/Blob nội bộ, kiểm tra MIME & kích thước file).
  - Luồng Bảo mật: Đổi mật khẩu / Đặt mật khẩu lần đầu, Khôi phục mật khẩu, Danh sách Phiên hoạt động (`UserRefreshToken`), Thu hồi từng phiên, Đăng xuất tất cả thiết bị (`Logout All Devices`), Liên kết / Hủy liên kết Google.
  - Trang Angular `/profile` (bảo vệ bởi `AuthGuard`) với 3 khu vực/tab rõ ràng: **Tổng quan**, **Thông tin cá nhân**, **Bảo mật**, gắn lối tắt vào menu tài khoản trên Header Khách hàng.
  - Tự động điền thông tin liên hệ (Họ tên, Email, SĐT) từ hồ sơ vào trang `/booking-checkout` (`RM-015`).
  - Đồng bộ song ngữ VI/EN (`vi.json`, `en.json`, `fallback-localizations.ts`) và kiểm thử tự động Backend + Angular.
- **Ngoài phạm vi (Out-of-Scope):**
  - Trang quản lý hồ sơ nhân sự nội bộ (Admin / Tenant / Manager / Receptionist).
  - Hệ thống điểm thưởng / hạng thành viên Loyalty (Silver/Gold/Platinum).
  - Tự xóa vĩnh viễn tài khoản (GDPR Hard Delete).

### 1.3. Nguyên tắc nghiệp vụ cốt lõi (Business Rules)

- **BR-001 (Chính Chủ Tuyệt Đối — Zero IDOR):**
  - Mọi API đọc/ghi hồ sơ, đổi email, đổi SĐT, đổi mật khẩu, xem/thu hồi phiên đăng nhập và liên kết Google đều lấy danh tính duy nhất từ `CurrentUser.Id` (JWT đã xác thực). Khách hàng tuyệt đối không thể xem hoặc sửa hồ sơ của người dùng khác.
- **BR-002 (Khóa Trường Hệ Thống — Read-Only System Fields):**
  - `CustomerId` (`IdentityUser.Id`), `CreationTime`, `IsActive`, `EmailConfirmed`, `PhoneNumberConfirmed` là các trường do hệ thống quản lý; Backend bỏ qua hoàn toàn mọi cố gắng ghi đè từ payload client.
- **BR-003 (Tính Duy Nhất & Xác Minh Email — `Q2`):**
  - Email mới bắt buộc đúng định dạng, khác email hiện tại và chưa tồn tại trên bất kỳ `IdentityUser` nào khác (so sánh chuẩn hóa không phân biệt hoa thường).
  - Thay đổi Email chỉ có hiệu lực sau khi khách nhập đúng mã OTP 6 chữ số đã gửi tới email mới trong thời hạn hiệu lực (mặc định 5–10 phút). Sau khi xác minh thành công, cập nhật `Email`, `NormalizedEmail`, đồng bộ `UserName` theo email mới (khi tài khoản dùng email làm tên đăng nhập) và đặt `EmailConfirmed = true`.
- **BR-004 (Xác Minh OTP Số Điện Thoại — `Q1`):**
  - Số điện thoại mới bắt buộc đúng định dạng hợp lệ và phải được xác minh bằng mã OTP 6 chữ số trước khi lưu chính thức (`PhoneNumber` & `PhoneNumberConfirmed = true`).
  - Sử dụng interface trừu tượng `IPhoneOtpSender`: sẵn sàng gửi qua SMS Gateway khi có cấu hình production, và ở môi trường Local/Dev tự động fallback gửi mã OTP qua Email đã xác minh của tài khoản kèm log Dev để kiểm thử trọn luồng.
  - Mọi phiên OTP (Email & SĐT) đều có thời gian chờ gửi lại (cooldown 60 giây), thời hạn hiệu lực và giới hạn tối đa 5 lần nhập sai trước khi vô hiệu hóa mã.
- **BR-005 (Chính Sách Đổi Mật Khẩu, Thu Hồi Phiên Khác & Tài Khoản Google — `Q3`):**
  - Nếu tài khoản đã có mật khẩu: bắt buộc xác thực `CurrentPassword` đúng mới cho đổi sang `NewPassword`; `NewPassword` phải khớp `ConfirmPassword` và thỏa chính sách mật khẩu mạnh Identity.
  - Nếu tài khoản đăng ký bằng Google và chưa có mật khẩu: cho phép thiết lập mật khẩu lần đầu mà không cần `CurrentPassword`.
  - Sau khi đổi mật khẩu thành công, hệ thống **giữ nguyên phiên hiện tại** và **tự động thu hồi toàn bộ các phiên đăng nhập trên các thiết bị khác** (`RevokedReason = "PasswordChanged"`).
  - Không cho phép **Hủy liên kết Google** nếu tài khoản chưa có mật khẩu đăng nhập (ngăn người dùng tự khóa tài khoản).
  - Khi liên kết Google mới: Google `sub` (ProviderKey) chưa được liên kết với tài khoản khác.
- **BR-006 (Quản Lý Phiên Đăng Nhập & Đăng Xuất Tất Cả Thiết Bị):**
  - Danh sách **Phiên hoạt động** truy vấn toàn bộ `UserRefreshToken` của `CurrentUser.Id` chưa bị thu hồi (`RevokedAt == null`) và chưa hết hạn (`ExpiresAt > UtcNow`), nhóm theo `TokenFamilyId` để mỗi thiết bị/trình duyệt hiển thị 1 dòng gọn gàng.
  - **Đăng xuất tất cả thiết bị** thu hồi toàn bộ `UserRefreshToken` của người dùng (`RevokedReason = "LogoutAllDevices"`), đồng thời xóa Refresh Token Cookie hiện tại và chuyển hướng về trang đăng nhập.
- **BR-007 (Thống Kê Lưu Trú 100% Dữ Liệu Thật):**
  - 4 chỉ số thống kê trên Tổng quan hồ sơ (`TotalBookings`, `CompletedBookings`, `ActiveBookings`, `TotalStayedNights`) được truy vấn trực tiếp từ bảng `Booking` theo `GuestId == CurrentUser.Id` (xuyên đa cơ sở / đa tenant nơi khách từng đặt phòng, tắt filter `IMultiTenant` có kiểm soát bằng điều kiện cứng `b.GuestId == currentUserId`).
  - `TotalStayedNights` = tổng số đêm thực tế (`Math.Max(1, (CheckOutDate.Date - CheckInDate.Date).Days)`) của các booking có trạng thái `Completed`.

---

## Clarifications

### Session 2026-12-18

- **Q1 (Kênh gửi OTP đổi Số điện thoại):** Trừu tượng hóa `IPhoneOtpSender` — sẵn sàng gắn SMS Gateway khi có cấu hình production, và ở môi trường Local/Dev tự fallback gửi mã OTP qua Email đã xác minh của tài khoản + log Dev để kiểm thử trọn luồng.
- **Q2 (Đồng bộ `UserName` khi đổi Email):** Có — đồng bộ cập nhật `UserName` theo Email mới (khi tài khoản dùng email làm tên đăng nhập) để khách hàng đăng nhập bằng Email mới ngay sau đó.
- **Q3 (Xử lý phiên sau khi Đổi mật khẩu):** Giữ nguyên phiên hiện tại và tự động thu hồi tất cả các phiên đăng nhập trên thiết bị khác (`RevokedReason = "PasswordChanged"`).

---

## 2. Kịch Bản Người Dùng & Kiểm Thử (User Scenarios & Testing)

### User Story 1 — Xem Tổng Quan Hồ Sơ & Thống Kê Lưu Trú (Priority: P1)

Khách hàng đã đăng nhập truy cập `/profile` từ menu tài khoản trên Header để xem thông tin tổng quan (avatar, họ tên, email, SĐT, ngày tham gia, trạng thái tài khoản) và các thống kê đặt phòng thật (tổng số booking, đã hoàn thành, đang hoạt động, tổng số đêm đã lưu trú).

**Lý do ưu tiên:** Là màn hình trung tâm của khách hàng, giúp xác nhận danh tính tài khoản và theo dõi lịch sử lưu trú tức thì.

**Kiểm thử độc lập:** Đăng nhập tài khoản khách có 2 đơn `Completed` (tổng 5 đêm) và 1 đơn `Confirmed`. Mở `/profile` → thấy đúng ảnh đại diện (hoặc chữ viết tắt nếu chưa có), họ tên, email, SĐT, ngày tạo tài khoản, badge `Hoạt động`, và 4 thẻ KPI: Tổng = 3, Đã hoàn thành = 2, Đang hoạt động = 1, Tổng số đêm = 5.

**Kịch bản chấp nhận:**
1. **Given** khách hàng đã đăng nhập, **When** bấm vào tên/avatar trên Header chọn **Hồ sơ cá nhân**, **Then** điều hướng tới `/profile` và hiển thị đầy đủ thông tin tổng quan + 4 thẻ thống kê khớp dữ liệu thật từ Backend.
2. **Given** người dùng chưa đăng nhập, **When** truy cập trực tiếp `/profile`, **Then** `AuthGuard` chặn và chuyển hướng sang trang đăng nhập kèm `returnUrl=/profile`.
3. **Given** khách hàng mới đăng ký chưa có đơn đặt phòng nào, **When** mở `/profile`, **Then** 4 thẻ thống kê hiển thị `0` rõ ràng, không dùng dữ liệu giả.

---

### User Story 2 — Cập Nhật Thông Tin Cá Nhân & Ảnh Đại Diện (Priority: P1)

Khách hàng chỉnh sửa ảnh đại diện (Avatar), tên (`FirstName`), họ (`LastName`), ngày sinh (`DateOfBirth`), giới tính (`Gender`), quốc tịch (`Nationality`) và địa chỉ (`Address`), trong khi `Customer ID` và `Ngày tham gia` được giữ ở chế độ chỉ đọc.

**Lý do ưu tiên:** Cho phép khách hàng tự duy trì thông tin chính xác và đồng bộ nhanh sang biểu mẫu đặt phòng `/booking-checkout`.

**Kiểm thử độc lập:** Tại tab **Thông tin cá nhân**, tải ảnh đại diện PNG < 2MB, sửa Họ/Tên, Ngày sinh, Giới tính, Quốc tịch, Địa chỉ rồi bấm **Lưu thay đổi** → toast thành công, tải lại trang dữ liệu vẫn lưu đúng, Header cập nhật ngay avatar/tên mới, mở `/booking-checkout` thấy thông tin liên hệ được điền sẵn.

**Kịch bản chấp nhận:**
1. **Given** khách hàng đang ở tab **Thông tin cá nhân**, **When** upload tệp ảnh hợp lệ (JPG/PNG/WebP ≤ 2MB), **Then** ảnh đại diện được lưu tại Backend và cập nhật tức thì ở cả trang `/profile` lẫn thanh Header.
2. **Given** khách hàng upload tệp sai định dạng (ví dụ `.exe`, `.pdf`) hoặc vượt dung lượng cho phép, **When** gửi lên, **Then** hệ thống từ chối và hiển thị thông báo lỗi rõ ràng.
3. **Given** khách hàng sửa `FirstName`, `LastName`, `DateOfBirth`, `Gender`, `Nationality`, `Address` và bấm Lưu, **When** Backend xử lý thành công, **Then** thông tin được lưu bền vững; mọi trường hệ thống (`CustomerId`, `CreationTime`) không bị thay đổi.
4. **Given** khách hàng nhập `DateOfBirth` ở tương lai, **When** bấm Lưu, **Then** Backend từ chối với lỗi validation hợp lệ.

---

### User Story 3 — Thay Đổi Email & Số Điện Thoại Có Xác Minh OTP (Priority: P1)

Khách hàng thay đổi địa chỉ Email (yêu cầu duy nhất + xác minh mã OTP gửi về email mới) hoặc thay đổi Số điện thoại (yêu cầu xác minh mã OTP trước khi áp dụng).

**Lý do ưu tiên:** Bảo vệ kênh liên lạc định danh và nhận thông báo/xác nhận đặt phòng, tránh chiếm đoạt tài khoản hoặc nhập sai thông tin liên hệ.

**Kiểm thử độc lập:**
- Đổi Email: nhập email đã tồn tại ở tài khoản khác → báo lỗi trùng; nhập email mới hợp lệ → nhận OTP → nhập đúng OTP → email tài khoản được cập nhật và hiển thị trạng thái đã xác minh.
- Đổi SĐT: nhập SĐT mới → yêu cầu gửi OTP → nhập sai OTP báo lỗi còn số lần thử → nhập đúng OTP → SĐT được cập nhật và hiển thị trạng thái đã xác minh.

**Kịch bản chấp nhận:**
1. **Given** khách hàng chọn **Thay đổi Email** và nhập một email đã thuộc về tài khoản khác, **When** gửi yêu cầu xác minh, **Then** Backend từ chối với thông báo email đã được sử dụng.
2. **Given** khách hàng nhập email mới chưa tồn tại, **When** bấm gửi mã xác minh và nhập đúng mã OTP còn hiệu lực, **Then** Email tài khoản được cập nhật thành công và `EmailConfirmed = true`.
3. **Given** khách hàng nhập sai mã OTP đổi Email hoặc SĐT quá 5 lần hoặc mã đã hết hạn, **When** bấm xác nhận, **Then** mã bị vô hiệu hóa và yêu cầu gửi mã mới.
4. **Given** khách hàng bấm gửi lại mã OTP trong vòng chưa đầy 60 giây, **When** gửi yêu cầu, **Then** hệ thống hiển thị đếm ngược thời gian chờ (cooldown) và chặn spam.

---

### User Story 4 — Bảo Mật Tài Khoản: Đổi Mật Khẩu, Khôi Phục Mật Khẩu, Phiên Hoạt Động & Liên Kết Google (Priority: P1)

Khách hàng quản lý toàn diện bảo mật tài khoản tại tab **Bảo mật**: đổi mật khẩu, truy cập khôi phục mật khẩu, kiểm tra & đăng xuất các phiên đăng nhập đang hoạt động (hoặc đăng xuất tất cả thiết bị), và xem/quản lý liên kết Google.

**Lý do ưu tiên:** Đảm bảo chuẩn an toàn tài khoản cho nền tảng giao dịch đặt phòng trực tuyến, phối hợp chặt với kiến trúc Refresh Token Rotation (`RM-027`) và Google GIS (`RM-001`).

**Kiểm thử độc lập:**
- Đổi mật khẩu: nhập sai `CurrentPassword` → báo lỗi; nhập đúng và `NewPassword` hợp lệ → đổi thành công, đăng nhập lại bằng mật khẩu mới OK.
- Phiên hoạt động: đăng nhập trên 2 trình duyệt → mở tab Bảo mật thấy 2 phiên (1 phiên gắn nhãn *Phiên hiện tại*) → bấm **Đăng xuất tất cả thiết bị** → cả 2 trình duyệt đều bị thu hồi refresh token và yêu cầu đăng nhập lại.
- Google: tài khoản đã liên kết Google hiển thị trạng thái *Đã liên kết* kèm email Google; nếu chưa có mật khẩu thì nút Hủy liên kết bị khóa với hướng dẫn thiết lập mật khẩu trước.

**Kịch bản chấp nhận:**
1. **Given** tài khoản có mật khẩu hiện tại, **When** nhập đúng `CurrentPassword`, `NewPassword` mạnh và `ConfirmPassword` khớp, **Then** mật khẩu được cập nhật thành công.
2. **Given** tài khoản đăng ký bằng Google chưa có mật khẩu, **When** mở mục Mật khẩu trên tab Bảo mật, **Then** hiển thị biểu mẫu **Thiết lập mật khẩu lần đầu** (không yêu cầu `CurrentPassword`).
3. **Given** khách hàng bấm **Quên mật khẩu?**, **When** xác nhận khôi phục, **Then** điều hướng hoặc kích hoạt luồng khôi phục mật khẩu qua email (`RM-001`).
4. **Given** khách hàng đang đăng nhập trên nhiều thiết bị, **When** mở mục **Phiên đăng nhập hoạt động**, **Then** hiển thị danh sách phiên kèm thiết bị/trình duyệt, IP, thời gian đăng nhập và nhãn **Phiên hiện tại**; có thể thu hồi từng phiên khác hoặc bấm **Đăng xuất khỏi tất cả thiết bị**.
5. **Given** tài khoản đang đăng nhập bằng Google và chưa thiết lập mật khẩu, **When** xem mục Liên kết Google, **Then** nút **Hủy liên kết Google** bị vô hiệu hóa kèm giải thích cần tạo mật khẩu trước.

---

### Các Trường Hợp Biên (Edge Cases)

- **Đổi Email trong lúc tài khoản đang đăng nhập**: Sau khi đổi Email thành công, Backend cập nhật `Email` & `NormalizedEmail` (và đồng bộ `UserName` nếu tài khoản dùng email làm username); Frontend làm mới trạng thái phiên (`AuthState` / token) để tránh lệch thông tin hiển thị.
- **Số điện thoại chưa có SMS Gateway thương mại ở môi trường Dev/Local**: Cần thống nhất rõ trong giai đoạn Clarify cơ chế phát OTP cho SĐT (gửi qua SMS Provider cấu hình được + fallback gửi OTP qua Email/Dev log trong môi trường phát triển để kiểm thử được trọn luồng).
- **Avatar cũ bị thay thế**: Khi khách upload ảnh đại diện mới, hệ thống ghi đè hoặc dọn tệp cũ hợp lý để tránh phình dung lượng lưu trữ; nếu khách xóa avatar, quay về hiển thị chữ cái viết tắt tên.
- **Thu hồi phiên hiện tại hoặc Logout All Devices**: Xóa sạch `access_token`, xóa HttpOnly Refresh Token Cookie ở Backend và ngắt kết nối SignalR (`RM-029`) sạch sẽ trước khi chuyển về `/auth/login`.
- **Không dùng dữ liệu giả**: Nếu chưa có ảnh đại diện, ngày sinh, quốc tịch hay địa chỉ, hiển thị trạng thái trống thanh lịch ("Chưa cập nhật").

---

## 3. Yêu Cầu Chức Năng & Dữ Liệu (Functional Requirements & Data)

### 3.1. Yêu cầu chức năng (Functional Requirements)

- **FR-001 (Tổng quan hồ sơ & Thống kê)**: Cung cấp API `GET /api/app/customer/profile` trả về thông tin hồ sơ hiện tại (`CustomerId`, `AvatarUrl`, `FirstName`, `LastName`, `FullName`, `Email`, `EmailConfirmed`, `PhoneNumber`, `PhoneNumberConfirmed`, `DateOfBirth`, `Gender`, `Nationality`, `Address`, `CreationTime`, `IsActive`, `HasPassword`, `LoginMethods`, `IsGoogleLinked`, `GoogleEmail`) kèm đối tượng `Stats` (`TotalBookings`, `CompletedBookings`, `ActiveBookings`, `TotalStayedNights`).
- **FR-002 (Cập nhật Thông tin cá nhân)**: Cung cấp API `PUT /api/app/customer/profile` cho phép cập nhật `FirstName`, `LastName`, `DateOfBirth`, `Gender`, `Nationality`, `Address`; validate độ dài, ngày sinh hợp lệ (không lớn hơn ngày hiện tại, tuổi hợp lệ); bỏ qua hoàn toàn mọi trường hệ thống.
- **FR-003 (Upload & Xóa Avatar)**: Cung cấp API `POST /api/app/customer/profile/avatar` (multipart/form-data, chỉ chấp nhận `image/jpeg`, `image/png`, `image/webp`, tối đa 2MB) và `DELETE /api/app/customer/profile/avatar`.
- **FR-004 (Đổi Email có xác minh)**:
  - `POST /api/app/customer/profile/email/request-change`: Kiểm tra định dạng, kiểm tra duy nhất trên toàn hệ thống, áp dụng cooldown 60s, tạo mã OTP 6 số có hạn và gửi tới email mới.
  - `POST /api/app/customer/profile/email/confirm-change`: Xác thực mã OTP (tối đa 5 lần sai), cập nhật `Email` & `EmailConfirmed = true`, ghi nhận thành công.
- **FR-005 (Đổi Số điện thoại có xác minh OTP)**:
  - `POST /api/app/customer/profile/phone/request-change`: Kiểm tra định dạng SĐT, áp dụng cooldown 60s, tạo mã OTP 6 số có hạn và gửi qua kênh OTP cấu hình.
  - `POST /api/app/customer/profile/phone/confirm-change`: Xác thực mã OTP (tối đa 5 lần sai), cập nhật `PhoneNumber` & `PhoneNumberConfirmed = true`.
- **FR-006 (Đổi mật khẩu & Đặt mật khẩu lần đầu)**:
  - `POST /api/app/customer/profile/security/change-password`: Kiểm tra `CurrentPassword` (nếu `HasPassword == true`), kiểm tra `NewPassword == ConfirmPassword`, áp dụng chính sách mật khẩu Identity, cập nhật mật khẩu.
  - Hỗ trợ liên kết/kích hoạt luồng `Forgot Password` sẵn có của `RM-001`.
- **FR-007 (Phiên đăng nhập hoạt động & Đăng xuất tất cả thiết bị)**:
  - `GET /api/app/customer/profile/security/sessions`: Trả về danh sách phiên đăng nhập đang hoạt động từ `UserRefreshToken` (nhóm theo `TokenFamilyId`), đánh dấu `IsCurrentSession` bằng cách đối chiếu Refresh Token Cookie hiện tại.
  - `POST /api/app/customer/profile/security/sessions/{tokenFamilyId}/revoke`: Thu hồi 1 phiên cụ thể thuộc `CurrentUser.Id`.
  - `POST /api/app/customer/profile/security/logout-all`: Thu hồi toàn bộ `UserRefreshToken` của `CurrentUser.Id` và xóa cookie phiên hiện tại.
- **FR-008 (Quản lý liên kết Google)**:
  - Hiển thị phương thức đăng nhập hiện tại và trạng thái liên kết Google trên tab Bảo mật.
  - `POST /api/app/customer/profile/security/google/link`: Xác thực Google ID Token (`GoogleTokenValidator`), kiểm tra chưa gắn cho tài khoản khác, gắn `IdentityUserLogin("Google", sub, "Google")` vào `CurrentUser`.
  - `POST /api/app/customer/profile/security/google/unlink`: Kiểm tra tài khoản đã có mật khẩu (`HasPassword == true`), gỡ liên kết Google khỏi `CurrentUser`.
- **FR-009 (Tích hợp Giao diện Khách hàng & Đồng bộ Checkout)**:
  - Xây dựng trang `/profile` theo đúng Concept Khách hàng (`#990000` / `#000000` / `#FFFFFF`), sử dụng `<bh-date-input>`, `<bh-searchable-select>`, `<bh-modal>` (0 native `<select>`, 0 native `<input type="date">`).
  - Gắn lối tắt **Hồ sơ cá nhân** vào menu người dùng trên Header Khách hàng (`PublicLayoutComponent`).
  - Đồng bộ tự động điền thông tin cá nhân mới nhất khi khách mở `/booking-checkout` (`RM-015`).
  - Song ngữ đầy đủ VI/EN (`vi.json`, `en.json`, `fallback-localizations.ts`).

### 3.2. Thực thể chính (Key Entities)

- **CustomerProfile** (hoặc mở rộng `IdentityUser` — chốt phương án lưu trữ ở bước Plan):
  - `UserId` (`Guid`, khóa duy nhất gắn `IdentityUser`), `AvatarUrl` (`string?`), `DateOfBirth` (`DateTime?`), `Gender` (`CustomerGender?`: `Male`, `Female`, `Other`, `PreferNotToSay`), `Nationality` (`string?`, mã quốc gia ISO hoặc tên chuẩn), `Address` (`string?`).
- **ProfileVerificationOtp** (lưu Distributed Cache với TTL cố định — tương tự `UserRegistrationStateCacheItem` của `RM-001`):
  - `UserId`, `Channel` (`Email` | `Phone`), `TargetValue` (email/SĐT mới), `OtpHash`, `ExpiresAtUtc`, `AttemptCount`, `LastSentAtUtc`.
- **UserRefreshToken** (tái sử dụng 100% từ `RM-027`, không đổi schema):
  - Truy vấn theo `UserId`, nhóm theo `TokenFamilyId`, đọc `UserAgent`, `CreatedByIp`, `CreatedAt`, `ExpiresAt`, `RevokedAt`.
- **IdentityUserLogin** (bảng chuẩn ABP Identity):
  - Lưu liên kết nhà cung cấp `Google` (`LoginProvider = "Google"`, `ProviderKey = googleSub`).

---

## 4. Tiêu Chí Thành Công (Success Criteria)

- **SC-001**: Khách hàng đã đăng nhập có thể xem đầy đủ 6 thông tin cơ bản + 4 chỉ số thống kê lưu trú thật từ Backend trên `/profile` trong thời gian phản hồi API `< 500ms`.
- **SC-002**: 100% thao tác cập nhật thông tin cá nhân & ảnh đại diện được lưu bền vững, đồng bộ ngay lên Header và trang `/booking-checkout`; mọi nỗ lực gửi trường hệ thống (`CustomerId`, `CreationTime`) trong request đều bị bỏ qua/từ chối.
- **SC-003**: Thay đổi Email trùng lặp bị chặn 100%; thay đổi Email hoặc Số điện thoại chỉ có hiệu lực sau khi xác minh đúng mã OTP còn hạn; nhập sai quá 5 lần hoặc gửi lại trước 60s đều bị chặn đúng quy tắc.
- **SC-004**: Đổi mật khẩu, xem danh sách Phiên hoạt động, thu hồi từng phiên và **Đăng xuất khỏi tất cả thiết bị** hoạt động chính xác 100% trên `UserRefreshToken` (`RM-027`); trạng thái liên kết Google hiển thị chính xác và chặn hủy liên kết khi tài khoản chưa có mật khẩu.
- **SC-005**: Không còn bất kỳ native `<select>` / `<input type="date">` hay dữ liệu giả nào; `BookingHotel.HttpApi.Host` build 0 Errors/0 Warnings, `ngc --noEmit` 0 Errors, và các unit/integration tests cho `CustomerProfileAppService` pass 100%.

---

## 5. Điểm Cần Làm Rõ (Open Questions)

*Tất cả 3 câu hỏi làm rõ đã được chốt trong mục **Clarifications (Session 2026-12-18)** — sẵn sàng chuyển sang `/speckit.plan RM-032`.*
