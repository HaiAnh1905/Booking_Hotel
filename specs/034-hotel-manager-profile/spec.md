# Đặc Tả Chức Năng: Trang Hồ Sơ Cá Nhân Riêng Cho Hotel Manager (RM-034)

**Nhánh / Thư mục tính năng:** `034-hotel-manager-profile`  
**Ngày tạo:** 2026-12-18  
**Trạng thái:** Clarified — Ready for Planning  
**Mã Roadmap:** `RM-034`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Module:** Hotel Manager Portal (`ManagerProfile`, `Identity`, `Auth`)  
**Priority:** P1  
**Nguồn yêu cầu:** `/speckit.specify RM-034` (dựa trên `docs/roadmap.md#RM-034` — thiết kế trang hồ sơ cá nhân riêng cho vai trò `HotelManager` tại `/manager/profile`, tách biệt với hồ sơ khách sạn `/manager/hotel-profile` và hồ sơ khách hàng `/profile` `RM-032`)

---

## 1. Tổng quan (Overview)

### 1.1. Mục tiêu

Xây dựng trang **Hồ sơ cá nhân riêng cho Hotel Manager (`/manager/profile`)** bên trong không gian `HotelManagerLayoutComponent` (chuẩn Concept *Operational Manager Console* — Đen `#000000`, Điểm nhấn Cyan `#00FFFF`, Nền Trắng `#FFFFFF`), giúp nhân sự quản lý khách sạn chủ động quản lý thông tin tài khoản, bảo mật đăng nhập và theo dõi rõ phạm vi cơ sở khách sạn được phân công quản lý — hoàn toàn tách biệt với:
- **Hồ sơ cơ sở khách sạn (`/manager/hotel-profile`)**: quản lý thông tin thương hiệu/chi nhánh khách sạn (tên KS, địa chỉ, ảnh khách sạn, tiện ích, giờ check-in/out).
- **Hồ sơ khách hàng (`/profile`, `RM-032`)**: dành cho khách đặt phòng (thống kê booking cá nhân, liên kết Google, giao diện đỏ sẫm `#990000`).

Trang `/manager/profile` bao gồm **3 khu vực chính**:

1. **Tổng quan hồ sơ & Phạm vi quản lý (Overview & Assignment Scope)**:
   - Hiển thị thông tin định danh nhân sự: **Ảnh đại diện (Avatar)**, **Họ và tên**, **Tên đăng nhập (`UserName`)**, **Email công việc**, **Số điện thoại**, **Ngày tham gia hệ thống (`CreationTime`)**, **Trạng thái tài khoản (`Active` / `Inactive`)**, **Mã nhân sự (`UserId`)**.
   - Hiển thị **Thông tin công việc chỉ đọc** (do Tenant Admin quản lý tại `RM-007`, Manager tuyệt đối không tự chỉnh sửa):
     - **Chuỗi khách sạn / Tenant** (`TenantName`).
     - **Vai trò đang nắm giữ** (`HotelManager`, hoặc kiêm nhiệm `HotelManager` + `Receptionist`).
     - **Danh sách cơ sở khách sạn được phân công phụ trách (`UserHotelAssignment`)**: tên khách sạn, mã cơ sở, địa chỉ/thành phố, trạng thái cơ sở, và nút **Chuyển nhanh** sang cơ sở đó trên `PropertyContextService` (đồng bộ Topbar).
   - **Thống kê hoạt động vận hành thật** từ Backend của chính Manager (`CurrentUser.Id`):
     - **Số cơ sở đang phụ trách** (`AssignedHotelsCount`)
     - **Số phiếu ngoại lệ đã duyệt / từ chối** (`ReviewedApprovalsCount` trên `OperationalApprovalTicket`)
     - **Số đợt đóng phòng đã xử lý / xác nhận khôi phục** (`HandledClosuresCount` trên `RoomClosure`)
2. **Thông tin cá nhân & Liên hệ (Personal Information)**:
   - **Avatar**: Upload / thay đổi / xóa ảnh đại diện (JPG/PNG/WebP ≤ 2MB, kiểm tra magic bytes, đồng bộ tức thì lên Topbar `HotelManagerLayoutComponent`).
   - **Chỉnh sửa thông tin cá nhân được phép**: `FirstName` (Tên), `LastName` (Họ & tên đệm), `PhoneNumber` (Số điện thoại liên hệ công việc), `DateOfBirth` (Ngày sinh qua `<bh-date-input>`, 18–120 tuổi), `Gender` (Giới tính qua `<bh-searchable-select>` hoặc radio), `Address` (Địa chỉ).
   - **Khóa trường hệ thống & trường do Tenant Admin quản lý**: `UserId`, `UserName`, `CreationTime`, `IsActive`, `TenantName`, `Roles`, `AssignedHotels` luôn chỉ đọc ở cả UI lẫn Backend. *(Email công việc: chốt trong bước Clarify xem khóa chỉ đọc do Tenant Admin quản lý hay cho đổi có xác minh OTP)*.
3. **Bảo mật tài khoản & Phiên đăng nhập (Account Security)**:
   - **Đổi mật khẩu (`Change Password`)**: Yêu cầu `CurrentPassword`, `NewPassword`, `ConfirmPassword` (kiểm tra chính sách mật khẩu mạnh Identity). Sau khi đổi thành công, giữ nguyên phiên hiện tại và tự động thu hồi toàn bộ phiên đăng nhập trên các thiết bị khác (`RevokedReason = "PasswordChanged"`).
   - **Phiên đăng nhập hoạt động (`Active Sessions`)**: Liệt kê các phiên đang hoạt động từ `UserRefreshToken` (`RM-027`, nhóm theo `TokenFamilyId`), hiển thị thiết bị/trình duyệt, IP, thời gian đăng nhập, thời hạn, gắn nhãn **Phiên hiện tại**, cho phép thu hồi từng phiên khác.
   - **Đăng xuất khỏi tất cả thiết bị (`Logout All Devices`)**: Thu hồi toàn bộ `UserRefreshToken` của Manager (`RevokedReason = "LogoutAllDevices"`), xóa HttpOnly cookie, dừng SignalR và chuyển về `/auth/login`.

### 1.2. Phạm vi rõ ràng (Scope Boundaries)

- **Trong phạm vi (In-Scope):**
  - Tái sử dụng 100% hạ tầng sẵn có: `IdentityUser` + `ExtraProperties` (`AvatarUrl`, `DateOfBirth`, `Gender`, `Address`, `LastProfileUpdatedAtUtc`, `LastPasswordChangedAtUtc` từ `RM-032`), `UserHotelAssignment`, `UserRefreshToken` (`RM-027`), `OperationalApprovalTicket`, `RoomClosure` — **0 EF Core Migration mới**.
  - API Backend độc lập cho Manager: `IManagerProfileAppService`, `ManagerProfileAppService`, `ManagerProfileController` tại `/api/app/manager/profile/...`, bảo vệ chặt bằng vai trò `HotelManager` và `CurrentUser.Id` (Zero IDOR).
  - Trang Angular `/manager/profile` bên trong `HotelManagerLayoutComponent`, bảo vệ bằng `hotelManagerGuard` + `firstLoginPasswordChangeGuard`.
  - Gắn lối tắt **Hồ sơ cá nhân (`/manager/profile`)** vào menu người dùng trên Topbar `HotelManagerLayoutComponent`, đồng bộ tức thì Avatar & Họ tên lên Topbar.
  - Song ngữ đầy đủ VI/EN (`vi.json`, `en.json`, `fallback-localizations.ts`) và kiểm thử tự động Backend.
- **Ngoài phạm vi (Out-of-Scope):**
  - Thay đổi trang hồ sơ cơ sở khách sạn (`/manager/hotel-profile`).
  - Cho phép Manager tự đổi vai trò, tự gán/gỡ cơ sở khách sạn hoặc tự khóa/mở tài khoản (thuộc thẩm quyền `TenantAdmin` `RM-007`).
  - Trang hồ sơ cho `SystemAdmin`, `TenantAdmin`, hoặc `Receptionist` (có thể mở rộng tương tự ở hạng mục sau nếu cần).
  - Liên kết Google cá nhân (tài khoản nhân sự nội bộ do Tenant Admin cấp phát đăng nhập bằng tài khoản/mật khẩu).

### 1.3. Nguyên tắc nghiệp vụ cốt lõi (Business Rules)

- **BR-001 (Chính Chủ & Đúng Vai Trò — Zero IDOR / Role Isolation):**
  - Mọi API dưới `/api/app/manager/profile/...` yêu cầu người dùng đã xác thực, mang vai trò `HotelManager` (bao gồm nhân sự kiêm nhiệm `HotelManager + Receptionist`) và luôn lấy danh tính từ `CurrentUser.Id`.
  - `Customer`, `Receptionist` thuần, hoặc người dùng chưa đăng nhập tuyệt đối không thể truy cập `/manager/profile` (UI guard + Backend `[Authorize]`).
- **BR-002 (Khóa Trường Hệ Thống & Phạm Vi Tổ Chức):**
  - `UserId`, `UserName`, `CreationTime`, `IsActive`, `TenantName`, `Roles`, `AssignedHotels` luôn ở chế độ chỉ đọc; Backend bỏ qua hoàn toàn mọi cố gắng ghi đè từ payload client.
- **BR-003 (Validation Thông Tin Cá Nhân & Độ Tuổi):**
  - `FirstName` bắt buộc; `DateOfBirth` (nếu nhập) phải hợp lệ và nằm trong độ tuổi **18–120 tuổi**; `PhoneNumber` đúng định dạng 8–15 chữ số; `Avatar` chỉ chấp nhận `JPG/PNG/WebP` ≤ 2MB (kiểm tra magic bytes).
- **BR-004 (An Toàn Mật Khẩu & Phiên Đăng Nhập `RM-027`):**
  - Đổi mật khẩu bắt buộc xác thực `CurrentPassword` (nếu tài khoản đã có mật khẩu), `NewPassword == ConfirmPassword`, thỏa chính sách mật khẩu mạnh Identity.
  - Sau khi đổi mật khẩu thành công, giữ nguyên phiên hiện tại và tự động thu hồi toàn bộ phiên trên các thiết bị khác (`RevokedReason = "PasswordChanged"`).
  - **Logout All Devices** thu hồi toàn bộ `UserRefreshToken` của `CurrentUser.Id` và xóa HttpOnly Refresh Token Cookie.
- **BR-005 (Thống Kê Tác Nghiệp Thật 100%):**
  - `AssignedHotelsCount`, `ReviewedApprovalsCount`, `HandledClosuresCount` truy vấn trực tiếp từ CSDL theo `CurrentUser.Id` trong phạm vi `CurrentTenant.Id`, tuyệt đối không dùng dữ liệu giả.

---

## Clarifications

### Session 2026-12-18

- **Q1 (Email công việc & Số điện thoại):** Khóa **Email công việc chỉ đọc** (chỉ `TenantAdmin` thay đổi tại `/tenant/staff`), còn **Số điện thoại** cho phép Hotel Manager tự sửa trực tiếp (validate 8–15 chữ số, không cần OTP).
- **Q2 (Giới hạn 30 ngày):** **Không khóa 30 ngày** — cho phép Manager cập nhật thông tin cá nhân & đổi mật khẩu linh hoạt khi cần (tài khoản vận hành nội bộ).
- **Q3 (Phong cách giao diện):** **Operational Manager Console** — bố cục 2 cột hiện đại, điểm nhấn Đen (`#000000`) & Cyan (`#00FFFF`), nền trắng (`#FFFFFF`), đồng bộ 100% với các trang `/manager/*`.

---

## 2. Kịch Bản Người Dùng & Kiểm Thử (User Scenarios & Testing)

### User Story 1 — Xem Tổng Quan Hồ Sơ & Danh Sách Cơ Sở Phụ Trách (Priority: P1)

Hotel Manager mở `/manager/profile` từ menu tài khoản trên Topbar để xem thông tin cá nhân, vai trò, chuỗi khách sạn, 3 chỉ số tác nghiệp thật và danh sách các cơ sở khách sạn mình được phân công quản lý.

**Kiểm thử độc lập:** Đăng nhập tài khoản `HotelManager` phụ trách 2 cơ sở khách sạn, đã duyệt 3 phiếu ngoại lệ. Bấm menu góc phải Topbar → **Hồ sơ cá nhân** → thấy đúng Avatar/Họ tên/Email/SĐT, chuỗi Tenant, badge vai trò `HotelManager`, 2 thẻ khách sạn phụ trách (có nút chuyển nhanh) và 3 KPI thật (`2`, `3`, ...).

**Kịch bản chấp nhận:**
1. **Given** Hotel Manager đã đăng nhập, **When** bấm menu tài khoản trên Topbar chọn **Hồ sơ cá nhân**, **Then** mở `/manager/profile` trong `HotelManagerLayoutComponent` với giao diện Đen/Cyan nhất quán và hiển thị đúng dữ liệu thật.
2. **Given** Hotel Manager phụ trách nhiều cơ sở, **When** bấm nút **Chuyển làm việc** trên 1 cơ sở trong danh sách phân công, **Then** `PropertyContextService` chuyển sang cơ sở đó và Topbar cập nhật tương ứng.
3. **Given** tài khoản `Customer` hoặc `Receptionist` thuần, **When** truy cập trực tiếp `/manager/profile` hoặc gọi API `/api/app/manager/profile`, **Then** bị chặn truy cập (redirect / `403 Forbidden`).

---

### User Story 2 — Cập Nhật Thông Tin Cá Nhân & Ảnh Đại Diện (Priority: P1)

Hotel Manager tải lên/xóa ảnh đại diện và chỉnh sửa thông tin cá nhân (Họ, Tên, SĐT, Ngày sinh, Giới tính, Địa chỉ) trong khi các trường hệ thống & tổ chức được khóa cứng.

**Kiểm thử độc lập:** Upload ảnh PNG ≤ 2MB → avatar trên trang và Topbar cập nhật ngay. Sửa Họ/Tên, SĐT, Ngày sinh (`1992-05-10`), Giới tính, Địa chỉ → bấm Lưu → tải lại trang dữ liệu giữ nguyên. Nhập ngày sinh < 18 tuổi → báo lỗi.

**Kịch bản chấp nhận:**
1. **Given** Manager upload ảnh JPG/PNG/WebP ≤ 2MB, **When** tải lên thành công, **Then** ảnh hiển thị ngay ở cả `/manager/profile` và Topbar.
2. **Given** Manager nhập ngày sinh dưới 18 tuổi hoặc sai định dạng tệp ảnh, **When** gửi yêu cầu, **Then** Backend từ chối với thông báo lỗi rõ ràng.
3. **Given** Manager cố gửi thêm `roles` hoặc `assignedHotelIds` trong request `PUT`, **When** Backend xử lý, **Then** các trường đó bị bỏ qua hoàn toàn.

---

### User Story 3 — Bảo Mật Tài Khoản: Đổi Mật Khẩu, Phiên Hoạt Động & Đăng Xuất Tất Cả Thiết Bị (Priority: P1)

Hotel Manager đổi mật khẩu, kiểm tra danh sách thiết bị đang đăng nhập, thu hồi từng phiên lạ hoặc đăng xuất toàn bộ thiết bị.

**Kiểm thử độc lập:** Đăng nhập trên 2 trình duyệt → đổi mật khẩu trên trình duyệt 1 → trình duyệt 1 vẫn giữ phiên, trình duyệt 2 bị thu hồi refresh token. Sau đó bấm **Đăng xuất khỏi tất cả thiết bị** → xác nhận → thu hồi toàn bộ token và chuyển về `/auth/login`.

**Kịch bản chấp nhận:**
1. **Given** Manager nhập đúng mật khẩu hiện tại và mật khẩu mới mạnh hợp lệ, **When** bấm Cập nhật mật khẩu, **Then** mật khẩu được đổi, phiên hiện tại giữ nguyên và các phiên khác bị thu hồi.
2. **Given** Manager xem danh sách **Active Sessions**, **When** bấm thu hồi một phiên không phải phiên hiện tại, **Then** phiên đó bị xóa khỏi danh sách và không thể refresh token nữa.
3. **Given** Manager bấm **Đăng xuất khỏi tất cả thiết bị** và xác nhận, **When** API hoàn tất, **Then** toàn bộ phiên bị thu hồi, cookie bị xóa, SignalR dừng và điều hướng về `/auth/login`.

---

## 3. Yêu Cầu Chức Năng (Functional Requirements)

- **FR-001**: `GET /api/app/manager/profile` — Trả về `ManagerProfileDto` (thông tin cá nhân, `UserName`, `TenantName`, `Roles`, `AssignedHotels`, `LastProfileUpdatedAt`/`NextProfileUpdateAllowedAt`, `LastPasswordChangedAt`/`NextPasswordChangeAllowedAt`, `Stats`).
- **FR-002**: `PUT /api/app/manager/profile` — Cập nhật `FirstName`, `LastName`, `PhoneNumber`, `DateOfBirth`, `Gender`, `Address` (validate tuổi 18–120, khóa trường hệ thống).
- **FR-003**: `POST /api/app/manager/profile/avatar` & `DELETE /api/app/manager/profile/avatar` (và phục vụ tệp qua endpoint công khai an toàn tái sử dụng `CustomerAvatarConsts` hoặc `/api/app/manager/profile/avatar/{fileName}`).
- **FR-004**: `POST /api/app/manager/profile/security/change-password` — Đổi mật khẩu + tự thu hồi phiên thiết bị khác (`RevokedReason = "PasswordChanged"`).
- **FR-005**: `GET /api/app/manager/profile/security/sessions`, `POST /api/app/manager/profile/security/sessions/{tokenFamilyId}/revoke`, `POST /api/app/manager/profile/security/logout-all`.
- **FR-006**: Trang Angular `/manager/profile` trong `HotelManagerLayoutComponent`, chuẩn Concept Đen `#000000` / Cyan `#00FFFF`, 0 native `<select>` / `<input type="date">`, lối tắt trong Topbar user dropdown, song ngữ VI/EN đầy đủ.

---

## 4. Điểm Cần Làm Rõ (Open Questions)

*Tất cả 3 câu hỏi làm rõ đã được chốt trong mục **Clarifications (Session 2026-12-18)** — sẵn sàng chuyển sang `/speckit.plan RM-034`.*
