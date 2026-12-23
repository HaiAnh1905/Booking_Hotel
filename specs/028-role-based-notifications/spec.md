# Đặc Tả Chức Năng: Trang Danh Sách Thông Báo & Chuông Thông Báo Theo Từng Vai Trò (RM-028)

**Nhánh / Thư mục tính năng:** `028-role-based-notifications`  
**Ngày tạo:** 2026-12-14  
**Trạng thái:** Clarified — Ready for Planning  
**Mã Roadmap:** `RM-028`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Module:** Role-Based Notifications (`System Admin`, `Tenant Admin`, `Hotel Manager`, `Receptionist`)  
**Priority:** P1  
**Nguồn yêu cầu:** `/speckit.specify RM-028` (dựa trên `docs/roadmap.md#RM-028`, mở rộng từ hệ thống thông báo Khách hàng `RM-022` sang toàn bộ 4 không gian quản trị theo vai trò `RM-006`)

---

## 1. Tổng quan (Overview)

### 1.1. Mục tiêu

Hiện tại mới chỉ có **Trang Khách hàng** sở hữu Chuông thông báo & Trung tâm Thông báo (`/notifications`, `RM-022`) và **Quầy Lễ tân** có chuông cảnh báo trả phòng cục bộ (`RM-020`). Các vai trò vận hành & quản trị (**System Admin**, **Tenant Admin**, **Hotel Manager**, **Receptionist**) chưa có một **Trang Danh sách Thông báo** tập trung theo đúng vai trò để theo dõi biến động công việc, phiếu phê duyệt ngoại lệ, khiếu nại SLA, sự cố gửi email hay cảnh báo bảo mật.

**RM-028** xây dựng **Trung tâm Thông báo Nội bộ theo Vai trò (Role-Based Notification Center)** gồm:

1. **Chuông Thông báo trên Topbar của cả 4 Portal Quản trị**: hiển thị huy hiệu số thông báo chưa đọc theo đúng bảng màu Concept từng vai trò (`#00FFFF`/`#000000` cho System Admin, Tenant Admin, Hotel Manager; `#99FF99`/`#808080` cho Receptionist), kèm hộp thả xuống xem nhanh các thông báo mới nhất và nút _"Xem tất cả"_.
2. **4 Trang Danh sách Thông báo chuyên biệt theo Portal**:
   - **System Admin**: `/admin/notifications`
   - **Tenant Admin**: `/tenant/notifications`
   - **Hotel Manager**: `/manager/notifications`
   - **Receptionist**: `/frontdesk/notifications`
     _(Trang Khách hàng `/notifications` đã có ở `RM-022` giữ nguyên độc lập cho vai trò `Customer`.)_
3. **Cô lập tuyệt đối theo Vai trò, Tenant và Cơ sở phụ trách**: mỗi nhân sự chỉ thấy thông báo dành cho đúng vai trò của portal đang truy cập, thuộc đúng `TenantId` và đúng `HotelId` đang chọn/được phân công (`UserHotelAssignment`).
4. **Trạng thái đọc độc lập theo từng nhân sự & Điều hướng sâu (_Deep-Link_)**: nhiều nhân sự cùng vai trò tại một cơ sở có trạng thái đọc riêng biệt; bấm vào từng thông báo tự động đánh dấu đã đọc và đưa thẳng tới màn hình nghiệp vụ liên quan (đơn đặt phòng, phiếu phê duyệt, folio, khiếu nại, log email, tài khoản...).

### 1.2. Phạm vi rõ ràng (Scope Boundaries)

- **Trong phạm vi (In-Scope):**
  - Thực thể lưu trữ thông báo nội bộ theo vai trò (`StaffNotification`) và bảng trạng thái đọc theo từng người dùng (`StaffNotificationReadState`).
  - Dịch vụ phát thông báo tập trung (`IStaffNotificationPublisher`) tích hợp non-blocking vào các luồng nghiệp vụ trọng yếu của 4 vai trò.
  - Bộ API Backend chuẩn hóa theo vai trò & phạm vi (lấy danh sách phân trang/lọc, đếm chưa đọc, đánh dấu đã đọc 1 mục / tất cả trong phạm vi hiện tại).
  - Thành phần UI dùng chung (Shared Notification Bell dropdown + Shared Notification Center page component) được tùy biến theme theo Concept màu sắc từng Portal và gắn vào 4 route `/admin/notifications`, `/tenant/notifications`, `/manager/notifications`, `/frontdesk/notifications` (cả trên Topbar lẫn menu Sidebar).
  - Hỗ trợ song ngữ động Việt – Anh (`vi.json`, `en.json`, `fallback-localizations.ts`) và định dạng ngày giờ theo ngôn ngữ (`BhDatePipe`).
- **Ngoài phạm vi (Out-of-Scope):**
  - WebSocket / SignalR push thời gian thực ở bước đầu (sử dụng cơ chế polling nhẹ định kỳ + làm mới khi đổi cơ sở/chuyển trang, tương tự `RM-022`).
  - Gửi thông báo nội bộ qua SMS, Zalo OA, Telegram hoặc Mobile Push.
  - Tính năng cho phép Quản trị viên soạn và gửi tin nhắn thông báo quảng bá thủ công (_Broadcast Announcement_).
  - Thay đổi logic thông báo của Khách hàng (`/notifications`, `RM-022`) hoặc Email Khách hàng (`RM-023`).

### 1.3. Nguyên tắc nghiệp vụ cốt lõi (Business Rules)

- **BR-001 (Cô lập 3 chiều — Role × Tenant × Hotel & Quyền hỗ trợ từ cấp trên):**
  - **System Admin** (`/admin/notifications`): chỉ nhận thông báo cấp Host (`TargetRole = SystemAdmin`, `TenantId = null`), chỉ tài khoản Host `SystemAdmin` được phép truy cập.
  - **Tenant Admin** (`/tenant/notifications`): chỉ nhận thông báo cấp chuỗi thuộc chính `CurrentTenant.Id` (`TargetRole = TenantAdmin`, `TenantId = CurrentTenant.Id`), cho phép `TenantAdmin` (và `SystemAdmin` Host khi hỗ trợ đúng Tenant).
  - **Hotel Manager** (`/manager/notifications`): chỉ nhận thông báo thuộc `TargetRole = HotelManager`, đúng `CurrentTenant.Id` và đúng `HotelId` đang chọn — cho phép `HotelManager` được gán cơ sở đó cùng cấp trên (`TenantAdmin`, `SystemAdmin`) khi mở Portal Quản lý đúng phạm vi bảo vệ của `RM-006`.
  - **Receptionist** (`/frontdesk/notifications`): chỉ nhận thông báo thuộc `TargetRole = Receptionist`, đúng `CurrentTenant.Id` và đúng `HotelId` đang chọn — cho phép `Receptionist` được gán cơ sở đó cùng cấp trên (`HotelManager`, `TenantAdmin`, `SystemAdmin`) khi mở Portal Lễ tân.
  - Trạng thái đã đọc luôn lưu độc lập theo `CurrentUser.Id`, kể cả khi cấp trên xuống hỗ trợ.
  - Nếu một nhân sự kiêm nhiệm nhiều vai trò (ví dụ vừa `HotelManager` vừa `Receptionist`), khi mở `/manager/notifications` chỉ thấy thông báo của vai trò `HotelManager`, và khi mở `/frontdesk/notifications` chỉ thấy thông báo của vai trò `Receptionist`.
  - Phạm vi lịch sử mặc định: hiển thị toàn bộ thông báo của cơ sở/portal phát sinh trong **90 ngày gần nhất** để nhân sự mới được phân công tiếp nhận bàn giao vẫn nắm được ngữ cảnh vận hành.
- **BR-002 (Trạng thái đọc riêng theo từng người dùng):** Một thông báo phát tới vai trò tại một cơ sở (ví dụ _"Phiếu phê duyệt ngoại lệ mới"_ gửi cho nhóm `HotelManager` của cơ sở A) có trạng thái đọc độc lập cho từng tài khoản (`StaffNotificationReadState` theo `(NotificationId, UserId)`). Người A đọc không làm mất trạng thái _Chưa đọc_ của người B.
- **BR-003 (Không xóa lịch sử kiểm toán):** Nhân sự chỉ được đánh dấu đã đọc (từng mục hoặc tất cả trong phạm vi portal/cơ sở đang xem), không được xóa thông báo để đảm bảo dấu vết vận hành.
- **BR-004 (Đa ngôn ngữ động — Dynamic Localization):** Lưu `EventType` và `MetadataJson` (mã đơn, tên khách, số phòng, loại phiếu, tên cơ sở, tên tenant, số tiền...) để render tiêu đề và nội dung theo đúng ngôn ngữ VI/EN hiện tại của người dùng; không lưu cứng văn bản 1 ngôn ngữ.
- **BR-005 (Chống trùng lặp & Non-Blocking Resilience):** Mỗi sự kiện nghiệp vụ gắn khóa `DeduplicationKey` để không tạo thông báo lặp; mọi lỗi khi phát thông báo nội bộ chỉ ghi log cảnh báo, tuyệt đối không làm thất bại giao dịch nghiệp vụ chính.
- **BR-006 (Phân cấp mức độ ưu tiên):** Mỗi thông báo có 1 trong 3 mức độ:
  - `Info` (Thông tin vận hành thường ngày: đơn mới, thanh toán thành công, phiếu được duyệt...),
  - `Warning` (Cần chú ý sớm: khách hủy đơn, Auto No-Show, đóng phòng ảnh hưởng booking, sắp quá giờ trả phòng),
  - `Urgent` (Khẩn cấp cần xử lý ngay: phiếu phê duyệt ngoại lệ mới, khiếu nại sắp/quá SLA, lỗi gửi Email Outbox vượt retry, phát hiện tái sử dụng Refresh Token / khóa tài khoản brute-force).
- **BR-007 (Không tự làm ồn cho chính người thao tác — Self-Action Suppression):** Với các sự kiện do nhân sự tạo ra có chỉ định `ActorUserId`, hệ thống không hiển thị/tự tạo trạng thái chưa đọc cho chính tài khoản đã thực hiện hành động đó (ngoại trừ các cảnh báo hệ thống/bảo mật/nền có `ActorUserId = null`).
- **BR-008 (Độc lập với nút Cảnh báo Trả phòng `RM-020`):** Tại Portal Lễ tân (`/frontdesk/*`), giữ nguyên nút **Cảnh báo Trả phòng realtime (`RM-020`)** hoạt động độc lập; đặt **Chuông Thông báo Lễ tân (`RM-028`)** ngay bên cạnh trên Topbar để không làm rối 2 luồng tác nghiệp.

---

## Clarifications

### Session 2026-12-14

- **Q1:** Trên Topbar Quầy Lễ tân (`/frontdesk/*`), hiển thị Chuông Thông báo mới (`RM-028`) và nút Cảnh báo Trả phòng sẵn có (`RM-020`) như thế nào? → **A:** Giữ nguyên nút Cảnh báo Trả phòng (`RM-020`) độc lập, đặt Chuông Thông báo Lễ tân (`RM-028`) cạnh bên trên Topbar.
- **Q2:** Khi cấp trên (như `TenantAdmin` / `SystemAdmin`) mở sang Portal con (`/manager/*` hoặc `/frontdesk/*`) để hỗ trợ vận hành, họ có xem được danh sách thông báo của Portal đó không? → **A:** Có — cho phép xem thông báo của đúng Portal & cơ sở đang mở nếu đủ quyền truy cập Portal đó (đồng nhất với Guard `RM-006`); trạng thái đọc lưu riêng từng tài khoản.
- **Q3:** Khi một nhân sự mới được phân công vào cơ sở khách sạn, họ nên thấy các thông báo chung của cơ sở phát sinh trước đó không? → **A:** Có — hiển thị đầy đủ lịch sử thông báo của cơ sở đó trong cửa sổ mặc định **90 ngày gần nhất** để nhân sự mới tiếp nhận bàn giao nắm được ngữ cảnh.

---

## 2. Ma trận Sự kiện Thông báo theo Vai trò (Role × Event Catalog)

| Vai trò đích (`TargetRole`) | Đường dẫn Portal           | Nhóm sự kiện (`Category`) | Sự kiện cụ thể (`EventType`)                                                                    | Mức ưu tiên        | Đích điều hướng (`ActionUrl`)                                    |
| --------------------------- | -------------------------- | ------------------------- | ----------------------------------------------------------------------------------------------- | ------------------ | ---------------------------------------------------------------- |
| **Receptionist**            | `/frontdesk/notifications` | Đặt phòng & Lưu trú       | Đơn đặt phòng mới cần tiếp nhận / phân phòng (`NewBookingReceived`)                             | `Info`             | `/frontdesk/reservations?bookingId=...`                          |
| **Receptionist**            | `/frontdesk/notifications` | Thanh toán                | Khách hoàn tất thanh toán trực tuyến (`BookingOnlinePaid`)                                      | `Info`             | `/frontdesk/reservations?bookingId=...`                          |
| **Receptionist**            | `/frontdesk/notifications` | Đặt phòng & Lưu trú       | Khách hủy đơn hoặc đơn tự chuyển No-Show (`BookingCancelledOrNoShow`)                           | `Warning`          | `/frontdesk/reservations?bookingId=...`                          |
| **Receptionist**            | `/frontdesk/notifications` | Phê duyệt ngoại lệ        | Phiếu yêu cầu ngoại lệ đã được duyệt / bị từ chối (`ApprovalTicketReviewed`)                    | `Info` / `Warning` | `/frontdesk/reservations?bookingId=...` hoặc `/frontdesk/folios` |
| **Hotel Manager**           | `/manager/notifications`   | Phê duyệt ngoại lệ        | Có phiếu yêu cầu phê duyệt ngoại lệ mới từ Lễ tân (`ApprovalTicketCreated`)                     | `Urgent`           | `/manager/approvals`                                             |
| **Hotel Manager**           | `/manager/notifications`   | Đặt phòng                 | Đơn đặt phòng mới / Khách hủy đơn / Auto No-Show (`ManagerBookingActivity`)                     | `Info` / `Warning` | `/manager/bookings`                                              |
| **Hotel Manager**           | `/manager/notifications`   | Khiếu nại & SLA           | Khiếu nại mới hoặc khiếu nại sắp/quá hạn SLA (`ComplaintSlaAlert`)                              | `Urgent`           | `/manager/feedback`                                              |
| **Hotel Manager**           | `/manager/notifications`   | Buồng phòng               | Đóng phòng khẩn cấp có đơn đặt phòng bị ảnh hưởng (`RoomClosureBookingImpact`)                  | `Warning`          | `/manager/rooms`                                                 |
| **Tenant Admin**            | `/tenant/notifications`    | Cơ sở chi nhánh           | Chi nhánh tạm ngưng hoạt động / kích hoạt lại (`HotelStatusChanged`)                            | `Warning` / `Info` | `/tenant/hotels`                                                 |
| **Tenant Admin**            | `/tenant/notifications`    | Nhân sự & Bảo mật         | Tài khoản nhân sự chuỗi bị khóa do brute-force (`StaffAccountLocked`)                           | `Urgent`           | `/tenant/staff`                                                  |
| **Tenant Admin**            | `/tenant/notifications`    | Gói giá chuỗi             | Gói giá chuỗi được cập nhật/ngừng mở bán ảnh hưởng chi nhánh (`RatePlanPolicyChanged`)          | `Info`             | `/tenant/rate-plans`                                             |
| **System Admin**            | `/admin/notifications`     | Quản trị Tenant           | Tenant mới được tạo hoặc thay đổi trạng thái (`TenantLifecycleChanged`)                         | `Info`             | `/admin/tenants`                                                 |
| **System Admin**            | `/admin/notifications`     | Hạ tầng Email             | Email khách hàng (`CustomerEmailLog`) thất bại sau tối đa số lần retry (`EmailDeliveryFailed`)  | `Urgent`           | `/admin/dashboard` (hoặc mục nhật ký email)                      |
| **System Admin**            | `/admin/notifications`     | Bảo mật hệ thống          | Phát hiện tái sử dụng Refresh Token (`RefreshTokenReuseDetected`) hoặc khóa tài khoản hàng loạt | `Urgent`           | `/admin/users`                                                   |

---

## 3. Kịch Bản Người Dùng & Kiểm Thử (User Scenarios & Testing)

### User Story 1 — Chuông Thông báo & Trang Danh sách Thông báo cho Lễ tân (`/frontdesk/notifications`) (Priority: P1)

Khi nhân viên Lễ tân đang trực quầy trên Portal Lễ tân (`/frontdesk/*`), họ nhìn thấy biểu tượng chuông thông báo kèm số chưa đọc trên Topbar (và mục **Thông báo** trên Sidebar). Khi có đơn đặt phòng mới, khách thanh toán online thành công, đơn bị hủy/No-Show hoặc Hotel Manager vừa duyệt/từ chối phiếu ngoại lệ do Lễ tân gửi lên, thông báo xuất hiện ngay đúng cơ sở đang trực và bấm vào sẽ mở thẳng màn hình xử lý tương ứng.

**Lý do ưu tiên:** Lễ tân là tuyến đầu vận hành 24/7; bỏ sót đơn mới hoặc kết quả duyệt phiếu ngoại lệ ảnh hưởng trực tiếp tới khách đang chờ tại quầy.

**Kiểm thử độc lập:** Đăng nhập `Receptionist` thuộc cơ sở A → tạo 1 phiếu ngoại lệ và để `HotelManager` duyệt → kiểm tra chuông trên `/frontdesk/*` tăng số chưa đọc, mở `/frontdesk/notifications` thấy đúng thông báo _Phiếu ngoại lệ đã được duyệt_, bấm vào đánh dấu đã đọc và chuyển tới đúng đơn đặt phòng/folio. Đăng nhập `Receptionist` cơ sở B → xác nhận không thấy thông báo của cơ sở A.

**Kịch bản chấp nhận:**

1. **Given** Lễ tân thuộc cơ sở A đang đăng nhập và có `2` thông báo chưa đọc của cơ sở A, **When** truy cập bất kỳ màn hình nào trong `/frontdesk/*`, **Then** chuông thông báo trên Topbar (chuẩn `#99FF99` / `#808080`) hiển thị badge `2`.
2. **Given** Lễ tân bấm mở dropdown chuông hoặc vào trang `/frontdesk/notifications`, **When** lọc theo `Chưa đọc` hoặc theo nhóm `Phê duyệt ngoại lệ`, **Then** danh sách chỉ trả về các thông báo khớp điều kiện thuộc cơ sở A, sắp xếp mới nhất trước.
3. **Given** Hotel Manager vừa phê duyệt phiếu giảm trừ Folio / Early Check-in của đơn `BK-001`, **When** Lễ tân bấm vào thông báo tương ứng, **Then** thông báo được đánh dấu đã đọc cho tài khoản Lễ tân đó (không ảnh hưởng trạng thái chưa đọc của Lễ tân khác cùng ca) và điều hướng thẳng tới màn hình đơn/folio tương ứng.

---

### User Story 2 — Chuông Thông báo & Trang Danh sách Thông báo cho Quản lý Cơ sở (`/manager/notifications`) (Priority: P1)

Khi Hotel Manager làm việc trên Portal Quản lý (`/manager/*`), họ nhận được thông báo tập trung ngay khi Lễ tân gửi phiếu phê duyệt ngoại lệ mới, khi có khiếu nại khách hàng mới/sắp quá SLA, khi có đơn đặt phòng mới/hủy/Auto No-Show hoặc khi đóng phòng ảnh hưởng booking tại cơ sở đang chọn.

**Lý do ưu tiên:** Giúp Hotel Manager phản hồi nhanh các yêu cầu phê duyệt từ quầy Lễ tân và xử lý kịp thời các cảnh báo SLA mà không phải liên tục chuyển qua lại giữa các trang.

**Kiểm thử độc lập:** Lễ tân gửi phiếu yêu cầu phê duyệt ngoại lệ tại cơ sở A → đăng nhập `HotelManager` cơ sở A → chuông trên Topbar `/manager/*` hiện badge chưa đọc, mở `/manager/notifications` thấy mục mức `Khẩn cấp (Urgent)`, bấm vào chuyển thẳng tới `/manager/approvals`. Khi Manager đổi sang cơ sở B (trên Property Switcher), danh sách thông báo và số đếm chưa đọc tự động cập nhật theo cơ sở B.

**Kịch bản chấp nhận:**

1. **Given** Lễ tân gửi phiếu phê duyệt ngoại lệ mới tại cơ sở A, **When** Hotel Manager đang chọn cơ sở A trên Topbar, **Then** thông báo `ApprovalTicketCreated` mức `Urgent` xuất hiện trên chuông và trang `/manager/notifications` (chuẩn Concept `#00FFFF` / `#000000`).
2. **Given** Hotel Manager phụ trách cả cơ sở A và cơ sở B, **When** chuyển Property Switcher từ cơ sở A sang cơ sở B, **Then** số đếm trên chuông và danh sách tại `/manager/notifications` lập tức tải lại dữ liệu chỉ thuộc cơ sở B.
3. **Given** `ComplaintSlaCheckWorker` phát hiện khiếu nại sắp/quá hạn SLA tại cơ sở A, **When** worker chạy, **Then** tạo duy nhất 1 thông báo `ComplaintSlaAlert` (chống trùng bằng `DeduplicationKey`) gửi tới `HotelManager` của cơ sở A.

---

### User Story 3 — Trang Danh sách Thông báo cho Quản trị Chuỗi (`/tenant/notifications`) & Quản trị Hệ thống (`/admin/notifications`) (Priority: P2)

Tenant Admin theo dõi các biến động cấp chuỗi tại `/tenant/notifications` (tạm ngưng/kích hoạt chi nhánh, nhân sự bị khóa brute-force, thay đổi gói giá chuỗi), còn System Admin theo dõi các cảnh báo cấp nền tảng Host tại `/admin/notifications` (Tenant mới, lỗi gửi Email Outbox vượt số lần retry, cảnh báo bảo mật phát hiện tái sử dụng Refresh Token).

**Lý do ưu tiên:** Khép kín khả năng giám sát chủ động ở cấp chuỗi và cấp toàn hệ thống, tách biệt hoàn toàn với tác nghiệp hàng ngày của chi nhánh.

**Kiểm thử độc lập:**

- Tạo tình huống tài khoản nhân sự chuỗi X bị khóa brute-force → đăng nhập `TenantAdmin` chuỗi X vào `/tenant/notifications` thấy cảnh báo `Urgent`, còn `TenantAdmin` chuỗi Y không thấy.
- Mô phỏng 1 bản ghi `CustomerEmailLog` thất bại quá 3 lần retry hoặc phát hiện `RefreshTokenReuseDetected` → đăng nhập `SystemAdmin` vào `/admin/notifications` thấy cảnh báo `Urgent`, còn `TenantAdmin` không có quyền truy cập endpoint cấp Host.

**Kịch bản chấp nhận:**

1. **Given** một cơ sở chi nhánh thuộc chuỗi X bị tạm ngưng hoạt động hoặc một nhân sự bị khóa brute-force, **When** `TenantAdmin` chuỗi X mở `/tenant/notifications`, **Then** thấy thông báo tương ứng và bấm vào đi tới `/tenant/hotels` hoặc `/tenant/staff`.
2. **Given** `CustomerEmailDeliveryWorker` đánh dấu 1 email thất bại vĩnh viễn sau 3 lần retry hoặc `RefreshTokenDomainService` phát hiện tái sử dụng token, **When** `SystemAdmin` mở `/admin/notifications`, **Then** thấy cảnh báo mức `Urgent` kèm thông tin tóm tắt (không lộ token thô hay mật khẩu) và liên kết xử lý.
3. **Given** `TenantAdmin` cố gọi API thông báo với `TargetRole = SystemAdmin` hoặc `HotelManager` cố truyền `hotelId` của cơ sở không được gán, **When** gửi yêu cầu tới Backend, **Then** Backend từ chối `403 Forbidden`.

---

### User Story 4 — Quản lý Đọc, Lọc, Tìm kiếm & Phân trang Thống nhất trên Trang Danh sách Thông báo (Priority: P1)

Trên cả 4 trang danh sách thông báo (`/admin/notifications`, `/tenant/notifications`, `/manager/notifications`, `/frontdesk/notifications`), nhân sự có thể lọc theo trạng thái (`Tất cả` / `Chưa đọc`), lọc theo nhóm sự kiện phù hợp vai trò, lọc theo mức độ ưu tiên (`Thông tin` / `Cảnh báo` / `Khẩn cấp`), tìm kiếm theo từ khóa (mã đơn, tên khách, tên cơ sở...), đánh dấu đã đọc từng mục hoặc _"Đánh dấu tất cả đã đọc"_, và chuyển trang mượt mà.

**Lý do ưu tiên:** Đảm bảo trải nghiệm nhất quán, dễ tìm lại thông báo cũ khi lượng sự kiện vận hành tăng cao.

**Kiểm thử độc lập:** Seed 25 thông báo nhiều mức độ và nhóm cho 1 cơ sở → kiểm tra phân trang, lọc `Chưa đọc`, lọc `Khẩn cấp`, tìm kiếm theo mã đơn, bấm _"Đánh dấu tất cả đã đọc"_ → badge trên chuông về `0` tức thì.

**Kịch bản chấp nhận:**

1. **Given** trang `/manager/notifications` đang có 12 thông báo chưa đọc, **When** người dùng chọn bộ lọc `Chưa đọc` và mức `Khẩn cấp`, **Then** chỉ hiển thị các thông báo thỏa mãn đồng thời cả hai tiêu chí.
2. **Given** người dùng bấm _"Đánh dấu tất cả đã đọc"_ trên `/frontdesk/notifications` khi đang chọn cơ sở A, **When** API hoàn tất, **Then** toàn bộ thông báo của vai trò `Receptionist` tại cơ sở A được đánh dấu đã đọc cho riêng tài khoản hiện tại, badge chuông cập nhật về `0`, và thông báo của cơ sở B (hoặc của nhân sự khác) không bị ảnh hưởng.
3. **Given** người dùng chuyển đổi ngôn ngữ giao diện giữa Tiếng Việt (`vi`) và Tiếng Anh (`en`), **When** tải lại hoặc xem danh sách thông báo, **Then** toàn bộ tiêu đề, mô tả, nhãn bộ lọc, mức độ ưu tiên và thời gian (`BhDatePipe`) đều hiển thị chuẩn theo ngôn ngữ đang chọn, không có chuỗi hardcode.

---

### Các Trường Hợp Biên (Edge Cases)

1. **Tài khoản kiêm nhiệm nhiều vai trò (ví dụ `HotelManager` + `Receptionist`):** Khi ở `/manager/*` chỉ đếm và hiển thị thông báo `TargetRole = HotelManager`; khi chuyển sang `/frontdesk/*` chỉ đếm và hiển thị thông báo `TargetRole = Receptionist`.
2. **Tài khoản quản trị chưa chọn cơ sở khách sạn (`currentHotelId == null`):** Ở `/manager/notifications` hoặc `/frontdesk/notifications`, nếu chưa có cơ sở nào được gán/chọn thì hiển thị trạng thái rỗng hướng dẫn rõ ràng, không gửi request với `hotelId` rỗng gây lỗi 400.
3. **Chuyển đổi cơ sở nhanh trên Property Switcher:** Hủy/bỏ qua kết quả request cũ (race condition) để tránh hiển thị nhầm thông báo của cơ sở trước đó sang cơ sở mới chọn.
4. **Thông báo trỏ tới đối tượng đã bị hủy/xóa mềm hoặc đổi trạng thái:** Khi bấm vào thông báo có `ActionUrl`, trang đích vẫn mở bình thường và hiển thị trạng thái hiện tại mới nhất của đối tượng (không văng lỗi 404 trắng trang).
5. **Trùng lặp sự kiện từ Background Worker (`ComplaintSlaCheckWorker`, `AutoNoShowWorker`, `CustomerEmailDeliveryWorker`):** Bắt buộc kiểm tra `DeduplicationKey` ở tầng Domain/DB trước khi chèn để không sinh hàng chục thông báo giống nhau mỗi chu kỳ quét.
6. **Không rò rỉ dữ liệu nhạy cảm trong `MetadataJson`:** Tuyệt đối không ghi mật khẩu, Refresh Token thô, số CCCD đầy đủ hay thông tin thẻ thanh toán vào nội dung/metadata thông báo.

---

## 4. Yêu Cầu Chức Năng (Functional Requirements)

- **FR-001 (Mô hình dữ liệu Thông báo Nội bộ & Trạng thái đọc riêng):** Hệ thống phải có 2 thực thể:
  - `StaffNotification` (bảng `AppStaffNotifications`): `Id`, `TenantId?`, `HotelId?`, `TargetRole` (enum: `SystemAdmin`, `TenantAdmin`, `HotelManager`, `Receptionist`), `TargetUserId?` (dùng khi nhắm đích danh 1 nhân sự, ví dụ người gửi phiếu duyệt), `ActorUserId?`, `Category`, `EventType`, `Severity` (`Info`, `Warning`, `Urgent`), `MetadataJson`, `ActionUrl`, `RelatedEntityId?`, `DeduplicationKey?`, `CreationTime`.
  - `StaffNotificationReadState` (bảng `AppStaffNotificationReadStates`): `Id`, `NotificationId`, `UserId`, `ReadAt` với Unique Index `(NotificationId, UserId)` để mỗi nhân sự theo dõi trạng thái đọc độc lập.
- **FR-002 (Phát thông báo tập trung & Chống trùng lặp):** Cung cấp dịch vụ `IStaffNotificationPublisher` kèm `StaffNotificationDomainService` xử lý chuẩn hóa `MetadataJson`, kiểm tra `DeduplicationKey` và bọc `try/catch` ghi log cảnh báo để không bao giờ làm lỗi luồng nghiệp vụ chính (`BR-005`).
- **FR-003 (Tích hợp phát sự kiện tự động cho cả 4 vai trò):** Gắn phát thông báo nội bộ tại các điểm nghiệp vụ đã nêu trong **Mục 2 (Ma trận Sự kiện)** cho `Receptionist`, `HotelManager`, `TenantAdmin` và `SystemAdmin`.
- **FR-004 (API Chuẩn hóa & Kiểm soát phạm vi tại Backend):** Xây dựng `StaffNotificationAppService` & `StaffNotificationController` (`/api/app/staff-notifications`) với các endpoint:
  - `GET /api/app/staff-notifications`: lấy danh sách phân trang theo `targetRole`, `hotelId?`, `isRead?`, `category?`, `severity?`, `keyword?`, `skipCount`, `maxResultCount`.
  - `GET /api/app/staff-notifications/unread-count`: đếm nhanh số thông báo chưa đọc theo `targetRole`, `hotelId?`.
  - `POST /api/app/staff-notifications/{id}/mark-as-read`: đánh dấu đã đọc 1 thông báo cho `CurrentUser.Id`.
  - `POST /api/app/staff-notifications/mark-all-as-read`: đánh dấu đã đọc toàn bộ thông báo chưa đọc trong phạm vi `(targetRole, hotelId?)` cho `CurrentUser.Id`.
    Mọi endpoint đều kiểm tra quyền vai trò + `TenantId` + quyền truy cập `HotelId` qua `UserHotelAssignment` (từ chối `403` nếu truy cập chéo vai trò/Tenant/cơ sở).
- **FR-005 (Chuông Thông báo trên Topbar của cả 4 Portal):** Tạo Shared Component `BhRoleNotificationBellComponent` nhận đầu vào `targetRole`, `hotelId?`, `themeVariant` (`management` hoặc `frontdesk`) và `listRoute`, gắn vào Topbar của cả 4 layout (`system-admin-layout`, `tenant-admin-layout`, `hotel-manager-layout`, `receptionist-layout`). Tự động cập nhật số chưa đọc định kỳ (ví dụ 60 giây) và ngay khi đổi cơ sở hoặc nhận sự kiện đã đọc từ trang danh sách.
- **FR-006 (Trang Danh sách Thông báo cho từng Role):** Tạo Shared Component `BhRoleNotificationListComponent` và cấu hình 4 route độc lập bảo vệ bởi đúng Guard hiện có (`systemAdminGuard`, `tenantAdminGuard`, `hotelManagerGuard`, `receptionistGuard`):
  - `/admin/notifications`
  - `/tenant/notifications`
  - `/manager/notifications`
  - `/frontdesk/notifications`
    Bổ sung mục menu **Thông báo** trên Sidebar của cả 4 Portal.
- **FR-007 (Lọc, Tìm kiếm, Đánh dấu đã đọc & Điều hướng sâu):** Trang danh sách hỗ trợ tab/bộ lọc `Tất cả` / `Chưa đọc`, lọc theo nhóm sự kiện của từng role, lọc mức độ ưu tiên (`Info` / `Warning` / `Urgent`), tìm kiếm từ khóa, dùng `<bh-searchable-select>` (tuyệt đối không dùng `<select>` thuần), phân trang, nút _"Đánh dấu tất cả đã đọc"_, và bấm vào item để đánh dấu đã đọc + điều hướng tới `ActionUrl`.
- **FR-008 (Đồng bộ giao diện theo Concept màu sắc từng Portal):**
  - Portal `System Admin`, `Tenant Admin`, `Hotel Manager`: tuân thủ Concept `#00FFFF` (Cyan) & `#000000` (Đen) / nền sáng sạch đồng nhất với các trang quản trị hiện có.
  - Portal `Receptionist`: tuân thủ Concept `#99FF99` (Xanh lá nhạt) & `#808080` (Xám).
- **FR-009 (Song ngữ VI/EN & Định dạng ngày chuẩn):** 100% nhãn UI, tiêu đề/nội dung thông báo động theo `EventType`, mức ưu tiên, trạng thái rỗng đều khai báo đầy đủ trong `vi.json`, `en.json` và `fallback-localizations.ts`; hiển thị ngày giờ qua `BhDatePipe` (`DD/MM/YYYY` cho VI, `MM/DD/YYYY` cho EN).
- **FR-010 (Kiểm thử tự động):** Bổ sung Unit/Integration Tests cho `StaffNotificationDomainService` & `StaffNotificationAppService` (cô lập Role/Tenant/Hotel, đọc độc lập giữa 2 user, deduplication, mark-all-as-read) và Angular Vitest tests cho service/component thông báo.

---

## 5. Thực Thể Cốt Lõi (Key Entities)

- **`StaffNotification`**: Đại diện một sự kiện thông báo nội bộ gắn phạm vi `TargetRole`, `TenantId?`, `HotelId?`, `TargetUserId?`, `ActorUserId?`, `Category`, `EventType`, `Severity`, `MetadataJson`, `ActionUrl`, `RelatedEntityId?`, `DeduplicationKey?`.
- **`StaffNotificationReadState`**: Bảng ánh xạ trạng thái đã đọc riêng theo từng nhân sự `(NotificationId, UserId, ReadAt)` giúp thông báo gửi tới một nhóm vai trò (ví dụ tất cả Lễ tân của cơ sở A) vẫn theo dõi trạng thái đọc chính xác cho từng người.

---

## 6. Tiêu Chí Thành Công (Success Criteria)

- **SC-001:** Cả 4 Portal (`System Admin`, `Tenant Admin`, `Hotel Manager`, `Receptionist`) đều có Chuông thông báo trên Topbar và Trang danh sách thông báo riêng hoạt động mượt mà với 100% dữ liệu thực từ Backend (Zero Mock Data).
- **SC-002:** Kiểm thử bảo mật xác nhận 100% không có rò rỉ chéo giữa các vai trò, giữa các Tenant, hoặc giữa các cơ sở khách sạn mà nhân sự không được phân công.
- **SC-003:** Khi 2 nhân sự cùng vai trò tại cùng cơ sở xem cùng 1 thông báo, hành động đánh dấu đã đọc của người A không làm thay đổi trạng thái chưa đọc của người B.
- **SC-004:** Chuyển đổi ngôn ngữ VI ↔ EN cập nhật tức thì 100% tiêu đề, nội dung thông báo và bộ lọc mà không cần tạo lại dữ liệu trong CSDL.
- **SC-005:** Không phát sinh lỗi hoặc chậm đáng kể các luồng đặt phòng, thanh toán, duyệt phiếu hay background worker ngay cả khi giả lập lỗi tại publisher thông báo.
- **SC-006:** Toàn bộ bộ test Backend (`Domain.Tests`, `EntityFrameworkCore.Tests`) và Angular (`ngc --noEmit`, Vitest) đạt **100% PASS** với 0 thẻ `<select>` thuần.
