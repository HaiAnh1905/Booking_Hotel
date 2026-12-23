# Đặc Tả Chức Năng: Trang Hồ Sơ Cá Nhân Riêng Cho Receptionist (RM-035)

**Nhánh / Thư mục tính năng:** `035-receptionist-profile`  
**Ngày tạo:** 2026-12-18  
**Trạng thái:** Implemented  
**Mã Roadmap:** `RM-035`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Module:** Receptionist / Frontdesk Portal (`FrontdeskProfile`, `Identity`, `Auth`)  
**Priority:** P1  
**Nguồn yêu cầu:** `/speckit.specify RM-035` (dựa trên `docs/roadmap.md#RM-035` — thiết kế trang hồ sơ cá nhân riêng cho vai trò `Receptionist` tại `/frontdesk/profile`, tách biệt với hồ sơ khách hàng `/profile` `RM-032` và hồ sơ Hotel Manager `/manager/profile` `RM-034`)

---

## 1. Tổng quan (Overview)

### 1.1. Mục tiêu

Xây dựng trang **Hồ sơ cá nhân riêng cho Receptionist (`/frontdesk/profile`)** bên trong không gian `ReceptionistLayoutComponent` (`angular/src/app/admin/frontdesk/receptionist-layout/` — *lưu ý: `docs/roadmap.md` gọi là `FrontdeskLayoutComponent`, tên component thực tế trong mã nguồn là `ReceptionistLayoutComponent`*), tuân thủ Concept *Frontdesk Speed* (Xanh lá `#99FF99`, Xám `#808080`, Đen `#000000`, Nền Trắng `#FFFFFF`), giúp nhân viên Lễ tân chủ động quản lý thông tin cá nhân, kiểm tra đúng cơ sở quầy trực cố định và bảo vệ tài khoản khi làm việc/đổi ca trên máy quầy dùng chung — hoàn toàn tách biệt với:
- **Hồ sơ khách hàng (`/profile`, `RM-032`)**: dành cho khách đặt phòng (thống kê booking cá nhân, liên kết Google, giao diện đỏ sẫm `#990000`).
- **Hồ sơ Hotel Manager (`/manager/profile`, `RM-034`)**: dành cho quản lý khách sạn (nhiều cơ sở phụ trách kèm nút chuyển nhanh `PropertyContextService`, giao diện Đen `#000000` / Cyan `#00FFFF`).

Trang `/frontdesk/profile` bao gồm **3 khu vực chính**:

1. **Tổng quan hồ sơ & Cơ sở quầy trực cố định (Overview & Assigned Property)**:
   - Hiển thị thông tin định danh nhân sự: **Ảnh đại diện (Avatar)**, **Họ và tên**, **Tên đăng nhập (`UserName`)**, **Email công việc**, **Số điện thoại**, **Ngày tham gia hệ thống (`CreationTime`)**, **Trạng thái tài khoản (`Active` / `Inactive`)**, **Mã nhân sự (`UserId`)**.
   - Hiển thị **Thông tin công việc chỉ đọc** (do Tenant Admin quản lý tại `RM-007`, Lễ tân tuyệt đối không tự chỉnh sửa):
     - **Chuỗi khách sạn / Tenant** (`TenantName`).
     - **Vai trò đang nắm giữ** (`Receptionist`, hoặc kiêm nhiệm `HotelManager` + `Receptionist`).
     - **Cơ sở khách sạn quầy trực cố định (`UserHotelAssignment`, ưu tiên `IsPrimary` / bản ghi đang hoạt động `IsActive = true`)**: tên khách sạn, mã cơ sở, địa chỉ/thành phố, trạng thái cơ sở (`Hotel.Status == Operating`). **Không hiển thị bộ chuyển đổi chi nhánh (NO branch switcher)** — Lễ tân chỉ gắn cố định 1 cơ sở trực (nếu chưa được phân công, hiển thị trạng thái trống rõ ràng `Manager:NotAssignedToHotel`).
   - **Thống kê tác nghiệp thật** từ Backend của chính Lễ tân (`CurrentUser.Id`):
     - **Số thao tác lưu trú đã xử lý** (`HandledStayOperationsCount` trên `StayOperationAuditLog` theo `ActorUserId == CurrentUser.Id`).
     - **Số phiếu ngoại lệ đã gửi duyệt** (`SubmittedApprovalsCount` trên `OperationalApprovalTicket` theo `RequestedByStaffId == CurrentUser.Id`).
     - **Số giao dịch thu tiền đã ghi nhận** (`RecordedPaymentsCount` trên `PaymentTransaction` theo `ProcessedByUserId == CurrentUser.Id`).
2. **Thông tin cá nhân & Liên hệ (Personal Information)**:
   - **Avatar**: Upload / thay đổi / xóa ảnh đại diện (JPG/PNG/WebP ≤ 2MB, kiểm tra magic bytes, phục vụ qua endpoint an toàn tương tự `RM-032`/`RM-034`, đồng bộ tức thì lên nút tài khoản Topbar `ReceptionistLayoutComponent` thay cho icon tĩnh mặc định).
   - **Chỉnh sửa thông tin cá nhân được phép**: `FirstName` (Tên), `LastName` (Họ & tên đệm), `PhoneNumber` (Số điện thoại liên hệ), `DateOfBirth` (Ngày sinh qua `<bh-date-input>`, độ tuổi **18–120 tuổi**, cảnh báo inline khi không hợp lệ), `Gender` (Giới tính qua `<bh-searchable-select>`), `Address` (Địa chỉ).
   - **Khóa trường hệ thống & trường do Tenant Admin quản lý**: `UserId`, `UserName`, `Email` (Email công việc), `CreationTime`, `IsActive`, `TenantName`, `Roles`, `AssignedHotel` luôn chỉ đọc ở cả UI lẫn Backend (chỉ `TenantAdmin` thay đổi tại `/tenant/staff`). `PhoneNumber` cho phép sửa trực tiếp (8–15 chữ số, không cần OTP) và **không áp dụng khóa 30 ngày** cho cập nhật thông tin hoặc đổi mật khẩu.
3. **Bảo mật tài khoản & Phiên đăng nhập (Account Security)**:
   - **Đổi mật khẩu (`Change Password`)**: Yêu cầu `CurrentPassword`, `NewPassword`, `ConfirmPassword` (kiểm tra chính sách mật khẩu mạnh Identity). Sau khi đổi thành công, giữ nguyên phiên hiện tại và tự động thu hồi toàn bộ phiên đăng nhập trên các thiết bị khác (`RevokedReason = "PasswordChanged"`).
   - **Phiên đăng nhập hoạt động (`Active Sessions`)**: Liệt kê các phiên đang hoạt động từ `UserRefreshToken` (`RM-027`, nhóm theo `TokenFamilyId`), hiển thị thiết bị/trình duyệt (tái sử dụng `UserAgentParser`), IP, thời gian đăng nhập, thời hạn, gắn nhãn **Phiên hiện tại**, cho phép thu hồi từng phiên khác.
   - **Đăng xuất khỏi tất cả thiết bị (`Logout All Devices`)**: Thu hồi toàn bộ `UserRefreshToken` của Lễ tân (`RevokedReason = "LogoutAllDevices"`), xóa HttpOnly cookie qua `IRefreshTokenCookieService.ClearRefreshToken()`, dừng SignalR và chuyển về `/auth/login` — đặc biệt quan trọng khi Lễ tân kết thúc ca trên máy tính quầy dùng chung.

### 1.2. Phạm vi rõ ràng (Scope Boundaries)

- **Trong phạm vi (In-Scope):**
  - Tái sử dụng 100% hạ tầng sẵn có: `IdentityUser` + `ExtraProperties` (`AvatarUrl`, `DateOfBirth`, `Gender`, `Address`, `LastProfileUpdatedAtUtc`, `LastPasswordChangedAtUtc`), `CustomerAvatarConsts.GetAvatarsDirectoryPath()`, `CustomerGenderValues`, `UserHotelAssignment`, `UserRefreshToken` (`RM-027`), `UserAgentParser`, `StayOperationAuditLog`, `OperationalApprovalTicket`, `PaymentTransaction` — **0 EF Core Migration mới**.
  - API Backend độc lập cho Frontdesk: `IFrontdeskProfileAppService`, `FrontdeskProfileAppService`, `FrontdeskProfileController` tại `/api/app/frontdesk/profile/...`, đồng bộ vai trò với `receptionistGuard` (`Receptionist,HotelManager,TenantAdmin,SystemAdmin,admin`) và luôn kiểm tra chặt `CurrentUser.Id` (Zero IDOR).
  - Trang Angular `/frontdesk/profile` bên trong `ReceptionistLayoutComponent`, bảo vệ bằng `canActivateChild: [receptionistGuard, firstLoginPasswordChangeGuard]` trong `frontdesk.routes.ts`.
  - Nâng cấp Topbar user dropdown trên `ReceptionistLayoutComponent`: gắn lối tắt **Hồ sơ cá nhân (`/frontdesk/profile`)**, hiển thị Avatar thật và đồng bộ tức thì khi Avatar / Họ tên thay đổi.
  - Song ngữ đầy đủ VI/EN (`vi.json`, `en.json`, `npm run sync:i18n` → `fallback-localizations.ts`) và kiểm thử tự động Backend.
- **Ngoài phạm vi (Out-of-Scope):**
  - Thay đổi trang hồ sơ khách hàng (`/profile`, `RM-032`) hoặc Hotel Manager (`/manager/profile`, `RM-034`).
  - Cho phép Lễ tân chuyển đổi sang cơ sở khách sạn khác, tự đổi vai trò, tự gán/gỡ `UserHotelAssignment` hoặc tự khóa/mở tài khoản (thuộc thẩm quyền `TenantAdmin` `RM-007`).
  - Quản lý lịch phân ca / chấm công (Shift Scheduling).
  - Liên kết Google cá nhân (tài khoản nhân sự nội bộ do Tenant Admin cấp phát đăng nhập bằng tài khoản/mật khẩu).

### 1.3. Nguyên tắc nghiệp vụ cốt lõi (Business Rules)

- **BR-001 (Chính Chủ & Đồng Bộ Guard — Zero IDOR / Role Isolation):**
  - Mọi API dưới `/api/app/frontdesk/profile/...` (trừ endpoint tải tệp avatar `GET .../avatar/{fileName}` `[AllowAnonymous]` an toàn) yêu cầu người dùng đã xác thực với `[Authorize(Roles = "Receptionist,HotelManager,TenantAdmin,SystemAdmin,admin")]` (khớp 100% `receptionistGuard` trong `role-guards.ts` để nhân sự kiêm nhiệm/quản lý/admin không gặp lỗi `403` khi mở `/frontdesk/profile`).
  - Mọi thao tác đọc/cập nhật/đổi mật khẩu/thu hồi phiên luôn lấy danh tính từ `CurrentUser.GetId()`, tuyệt đối không nhận `userId` từ client.
  - Tài khoản `Customer` hoặc người dùng chưa đăng nhập bị chặn truy cập hoàn toàn (redirect / `401` / `403`).
- **BR-002 (Khóa Trường Hệ Thống & Cơ Sở Quầy Trực Cố Định 1–1):**
  - `UserId`, `UserName`, `CreationTime`, `IsActive`, `TenantName`, `Roles`, `AssignedHotel` luôn ở chế độ chỉ đọc; Backend bỏ qua hoàn toàn mọi cố gắng ghi đè từ payload client.
  - Backend trả về duy nhất **1** cơ sở trực (`AssignedHotel?`) từ `UserHotelAssignment` đang hoạt động (`IsActive == true`, ưu tiên `IsPrimary == true`, sau đó `AssignedDate` mới nhất). Không cung cấp API chuyển chi nhánh.
- **BR-003 (Validation Thông Tin Cá Nhân & Độ Tuổi):**
  - `FirstName` bắt buộc; `DateOfBirth` (nếu nhập) phải hợp lệ và nằm trong độ tuổi **18–120 tuổi** (chuẩn hóa chuỗi `yyyy-MM-dd` từ `<bh-date-input>`); `PhoneNumber` đúng định dạng 8–15 chữ số; `Avatar` chỉ chấp nhận `JPG/PNG/WebP` ≤ 2MB (kiểm tra magic bytes).
- **BR-004 (An Toàn Mật Khẩu & Phiên Đăng Nhập `RM-027`):**
  - Đổi mật khẩu bắt buộc xác thực `CurrentPassword` (nếu tài khoản đã có mật khẩu), `NewPassword == ConfirmPassword`, thỏa chính sách mật khẩu mạnh Identity.
  - Sau khi đổi mật khẩu thành công, giữ nguyên phiên hiện tại và tự động thu hồi toàn bộ phiên trên các thiết bị khác (`RevokedReason = "PasswordChanged"`).
  - **Logout All Devices** thu hồi toàn bộ `UserRefreshToken` của `CurrentUser.GetId()` và xóa HttpOnly Refresh Token Cookie qua `IRefreshTokenCookieService.ClearRefreshToken()`.
- **BR-005 (Thống Kê Tác Nghiệp Thật 100%):**
  - `HandledStayOperationsCount`, `SubmittedApprovalsCount`, `RecordedPaymentsCount` truy vấn trực tiếp từ CSDL theo `CurrentUser.GetId()` trong phạm vi `CurrentTenant.Id`, tuyệt đối không dùng dữ liệu giả.

---

## Clarifications

### Session 2026-12-18

- **Q1 (Email công việc & Số điện thoại):** Khóa **Email công việc chỉ đọc** (chỉ `TenantAdmin` thay đổi tại `/tenant/staff`), còn **Số điện thoại** cho phép Receptionist tự sửa trực tiếp (validate 8–15 chữ số, không cần OTP — đồng bộ với `RM-034`).
- **Q2 (Giới hạn 30 ngày):** **Không khóa 30 ngày** — cho phép Receptionist cập nhật thông tin cá nhân & đổi mật khẩu linh hoạt khi cần (đặc biệt khi nghi lộ tài khoản ở máy quầy chung — đồng bộ với `RM-034`).
- **Q3 (Thống kê KPI & nút đăng xuất nhanh đổi ca):** Hiển thị đủ **3 KPI tác nghiệp thật** (`HandledStayOperationsCount`, `SubmittedApprovalsCount`, `RecordedPaymentsCount`) kèm **nút đăng xuất nhanh khi đổi ca** nổi bật ở thẻ Tổng quan/Bảo mật.

---

## 2. Kịch Bản Người Dùng & Kiểm Thử (User Scenarios & Testing)

### User Story 1 — Xem Tổng Quan Hồ Sơ & Cơ Sở Quầy Trực Cố Định (Priority: P1)

Nhân viên Lễ tân mở `/frontdesk/profile` từ menu tài khoản trên Topbar `ReceptionistLayoutComponent` để kiểm tra thông tin cá nhân, vai trò, chuỗi khách sạn, cơ sở quầy trực cố định và 3 chỉ số tác nghiệp thật của mình.

**Kiểm thử độc lập:** Đăng nhập tài khoản `Receptionist` được gắn vào khách sạn A, đã thực hiện 5 thao tác lưu trú, gửi 2 phiếu ngoại lệ và ghi nhận 3 giao dịch thu tiền. Bấm menu góc phải Topbar → **Hồ sơ cá nhân** → thấy đúng Avatar/Họ tên/Email/SĐT, chuỗi Tenant, badge vai trò `Receptionist`, 1 thẻ cơ sở quầy trực cố định (không có nút chuyển cơ sở) và 3 KPI thật (`5`, `2`, `3`).

**Kịch bản chấp nhận:**
1. **Given** Receptionist đã đăng nhập, **When** bấm menu tài khoản trên Topbar chọn **Hồ sơ cá nhân**, **Then** mở `/frontdesk/profile` trong `ReceptionistLayoutComponent` theo Concept *Frontdesk Speed* (`#99FF99` / `#808080` / `#000000`) và hiển thị đúng dữ liệu thật.
2. **Given** Receptionist xem thẻ cơ sở quầy trực, **When** quan sát giao diện, **Then** chỉ hiển thị duy nhất cơ sở được gắn cố định ở chế độ chỉ đọc và không có nút/dropdown chuyển sang cơ sở khác.
3. **Given** tài khoản `Customer` hoặc chưa đăng nhập, **When** truy cập trực tiếp `/frontdesk/profile` hoặc gọi API `/api/app/frontdesk/profile`, **Then** bị chặn truy cập (redirect / `401` / `403`).

---

### User Story 2 — Cập Nhật Thông Tin Cá Nhân & Ảnh Đại Diện (Priority: P1)

Nhân viên Lễ tân tải lên/xóa ảnh đại diện và chỉnh sửa thông tin cá nhân (Họ, Tên, SĐT, Ngày sinh, Giới tính, Địa chỉ) trong khi các trường hệ thống & tổ chức được khóa cứng.

**Kiểm thử độc lập:** Upload ảnh PNG ≤ 2MB → avatar trên `/frontdesk/profile` và Topbar `ReceptionistLayoutComponent` cập nhật ngay. Sửa Họ/Tên, SĐT, Ngày sinh (`1998-06-15`), Giới tính, Địa chỉ → bấm Lưu → tải lại trang dữ liệu giữ nguyên. Nhập ngày sinh dưới 18 tuổi → hiển thị cảnh báo đỏ inline và nút Lưu bị vô hiệu hóa / Backend từ chối.

**Kịch bản chấp nhận:**
1. **Given** Receptionist upload ảnh JPG/PNG/WebP ≤ 2MB, **When** tải lên thành công, **Then** ảnh hiển thị ngay ở cả `/frontdesk/profile` và Topbar.
2. **Given** Receptionist nhập ngày sinh dưới 18 tuổi hoặc sai định dạng tệp ảnh, **When** gửi yêu cầu, **Then** UI cảnh báo inline và Backend từ chối với thông báo lỗi rõ ràng.
3. **Given** Receptionist cố gửi thêm `roles`, `tenantId` hoặc `assignedHotelId` trong request `PUT`, **When** Backend xử lý, **Then** các trường đó bị bỏ qua hoàn toàn.

---

### User Story 3 — Bảo Mật Tài Khoản & Đăng Xuất Khi Đổi Ca (Priority: P1)

Nhân viên Lễ tân đổi mật khẩu, kiểm tra danh sách thiết bị đang đăng nhập, thu hồi từng phiên lạ hoặc đăng xuất toàn bộ thiết bị (ví dụ khi bàn giao máy quầy cuối ca).

**Kiểm thử độc lập:** Đăng nhập trên 2 trình duyệt → đổi mật khẩu trên trình duyệt 1 → trình duyệt 1 vẫn giữ phiên, trình duyệt 2 bị thu hồi refresh token. Sau đó bấm **Đăng xuất khỏi tất cả thiết bị** → xác nhận → thu hồi toàn bộ token, xóa cookie và chuyển về `/auth/login`.

**Kịch bản chấp nhận:**
1. **Given** Receptionist nhập đúng mật khẩu hiện tại và mật khẩu mới mạnh hợp lệ, **When** bấm Cập nhật mật khẩu, **Then** mật khẩu được đổi, phiên hiện tại giữ nguyên và các phiên khác bị thu hồi.
2. **Given** Receptionist xem danh sách **Active Sessions**, **When** bấm thu hồi một phiên không phải phiên hiện tại, **Then** phiên đó bị xóa khỏi danh sách và không thể refresh token nữa.
3. **Given** Receptionist bấm **Đăng xuất khỏi tất cả thiết bị** và xác nhận, **When** API hoàn tất, **Then** toàn bộ phiên bị thu hồi, cookie bị xóa, SignalR dừng và điều hướng về `/auth/login`.

---

## 3. Yêu Cầu Chức Năng (Functional Requirements)

- **FR-001**: `GET /api/app/frontdesk/profile` — Trả về `FrontdeskProfileDto` (thông tin cá nhân, `UserName`, `TenantName`, `Roles`, `AssignedHotel` duy nhất chỉ đọc, `LastProfileUpdatedAt`, `LastPasswordChangedAt`, `Stats`).
- **FR-002**: `PUT /api/app/frontdesk/profile` — Cập nhật `FirstName`, `LastName`, `PhoneNumber`, `DateOfBirth`, `Gender`, `Address` (validate tuổi 18–120, khóa trường hệ thống & tổ chức).
- **FR-003**: `POST /api/app/frontdesk/profile/avatar`, `DELETE /api/app/frontdesk/profile/avatar` và `GET /api/app/frontdesk/profile/avatar/{fileName}` (`[AllowAnonymous]`, trả `PhysicalFile` từ `CustomerAvatarConsts.GetAvatarsDirectoryPath()`).
- **FR-004**: `POST /api/app/frontdesk/profile/security/change-password` — Đổi mật khẩu + tự thu hồi phiên thiết bị khác (`RevokedReason = "PasswordChanged"`).
- **FR-005**: `GET /api/app/frontdesk/profile/security/sessions`, `POST /api/app/frontdesk/profile/security/sessions/{tokenFamilyId}/revoke`, `POST /api/app/frontdesk/profile/security/logout-all`.
- **FR-006**: Trang Angular `/frontdesk/profile` trong `ReceptionistLayoutComponent`, chuẩn Concept *Frontdesk Speed* (`#99FF99` / `#808080` / `#000000` / `#FFFFFF`), 0 native `<select>` / `<input type="date">` (dùng `<bh-searchable-select>` & `<bh-date-input>`), hiển thị 3 KPI tác nghiệp thật + nút **Đăng xuất nhanh khi đổi ca**, lối tắt **Hồ sơ cá nhân** & Avatar thật trong Topbar user dropdown, song ngữ VI/EN đầy đủ.

---

## 4. Điểm Cần Làm Rõ (Open Questions)

*Tất cả 3 câu hỏi làm rõ đã được chốt trong mục **Clarifications (Session 2026-12-18)** — sẵn sàng chuyển sang `/speckit.plan RM-035`.*
