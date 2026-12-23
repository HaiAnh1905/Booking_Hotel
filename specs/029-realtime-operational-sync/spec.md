# Đặc Tả Chức Năng: Cập Nhật Thời Gian Thực Toàn Hệ Thống qua SignalR (RM-029)

**Nhánh / Thư mục tính năng:** `029-realtime-operational-sync`  
**Ngày tạo:** 2026-12-14  
**Trạng thái:** Clarified — Ready for Planning  
**Mã Roadmap:** `RM-029`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Module:** Real-Time Operational Sync (`Frontdesk`, `Hotel Manager`, `Tenant Admin`, `System Admin`, `Customer`)  
**Priority:** P1  
**Nguồn yêu cầu:** `/speckit.specify RM-029` (dựa trên `docs/roadmap.md#RM-029`)

---

## 1. Tổng quan (Overview)

### 1.1. Mục tiêu

Hiện tại các màn hình tác nghiệp và quản trị trong hệ thống **Booking Hotel** cập nhật dữ liệu bằng cách người dùng tự tải lại trang (F5), chuyển tab hoặc chờ chu kỳ polling 60 giây (chuông thông báo `RM-020`, `RM-022`, `RM-028`). Trong môi trường vận hành khách sạn thực tế có nhiều Lễ tân, Quản lý cơ sở, Quản trị chuỗi và Khách hàng thao tác đồng thời, độ trễ này dẫn đến:
- Lễ tân không thấy ngay đơn đặt phòng mới vừa phát sinh hoặc trạng thái phòng vừa chuyển `Occupied` / `Vacant` / `Dirty` từ quầy khác.
- Hotel Manager và Tenant Admin phải tải lại Dashboard để xem số phòng đang sử dụng / phòng trống hoặc cập nhật bảng giá, Rate Plan.
- Nhân viên bị khóa tài khoản hoặc bị thu hồi quyền vẫn tiếp tục thao tác trên phiên cũ cho tới khi Access Token hết hạn.
- Chuông thông báo phải chờ tối đa 60 giây mới nhảy số chưa đọc thay vì phản hồi tức thì.

**RM-029** xây dựng hạ tầng **Cập nhật Thời gian thực Toàn hệ thống (Real-Time Operational Sync)** dựa trên **ASP.NET Core SignalR** (WebSocket ưu tiên, tự động dự phòng SSE/LongPolling), kết nối xác thực JWT (`RM-027`) và cô lập phạm vi truy cập tuyệt đối theo **Host / Tenant / Hotel / Role / User**, bao phủ đầy đủ **8 nhóm chức năng**:

1. **Quản lý đặt phòng**: Booking mới (khách đặt online / Manager tạo trực tiếp), hủy booking, thay đổi trạng thái đơn & thanh toán.
2. **Quản lý phòng**: Phòng chuyển trạng thái `Occupied`, `Vacant`, `Dirty` / `Clean`, đóng/mở bảo trì phòng (`RoomClosure`).
3. **Quản lý nhận/trả phòng**: Check-in (tiêu chuẩn & nhận sớm), Check-out (tiêu chuẩn, trả sớm, trả muộn), gia hạn lưu trú (`RM-017`) và đặt thêm phòng (`RM-021`).
4. **Quản lý giá phòng**: Giá phòng thay đổi (ghi đè ngày/hàng loạt), Rate Plan chuỗi & chi nhánh cập nhật / bật-tắt mở bán.
5. **Quản lý khách hàng**: Thông tin hồ sơ khách lưu trú thay đổi, xác minh CCCD/Passport, ghi chú nội bộ.
6. **Notification**: Đẩy sự kiện thông báo mới tức thì lên chuông thông báo & trang danh sách thông báo của Khách hàng (`RM-022`), 4 vai trò Quản trị (`RM-028`) và cảnh báo lưu trú Lễ tân (`RM-020`).
7. **Dashboard**: Tự động cập nhật tức thì KPI tổng số phòng, phòng đang sử dụng, phòng trống, công suất, đơn chờ xử lý trên Frontdesk / Manager / Tenant / System Dashboard.
8. **Quản lý nhân viên**: Nhân viên được phân quyền / đổi cơ sở phụ trách, tài khoản bị khóa / mở khóa (cập nhật danh sách ngay và cưỡng chế thu hồi phiên nếu tài khoản đang đăng nhập bị khóa).

### 1.2. Phạm vi rõ ràng (Scope Boundaries)

- **Trong phạm vi (In-Scope):**
  - Hợp đồng sự kiện thời gian thực dùng chung (`RealtimeEventType`, `RealtimeEventMessage`) trong tầng Domain.Shared.
  - SignalR Hub trung tâm (`BookingHotelRealtimeHub`) có xác thực JWT (`RM-027`), kiểm tra quyền sở hữu Tenant/Hotel qua `UserHotelAssignment` ở phía Backend khi tham gia nhóm, và quản lý vòng đời kết nối.
  - Dịch vụ phát sự kiện phía Backend (`IRealtimeEventPublisher` + triển khai SignalR) chạy **non-blocking** và chỉ phát **sau khi Unit of Work / giao dịch CSDL commit thành công** (tránh "phantom event" khi transaction rollback).
  - Tích hợp phát sự kiện tại toàn bộ 8 phân hệ nghiệp vụ Backend tương ứng.
  - Dịch vụ SignalR Client dùng chung ở Angular (`RealtimeConnectionService`) quản lý 1 kết nối WebSocket duy nhất cho mỗi tab trình duyệt, tự động kết nối lại (*automatic reconnect* với exponential backoff), tự đồng bộ lại nhóm cơ sở khi đổi `PropertyContextService.currentHotelId()`, và ngắt kết nối sạch khi đăng xuất.
  - Tích hợp lắng nghe & làm mới dữ liệu thông minh (có debounce `300ms` và bảo vệ form/modal đang mở) trên các màn hình thuộc 8 phân hệ + xử lý cưỡng chế đăng xuất khi nhận sự kiện `StaffAccountLocked` cho chính mình.
  - Chỉ báo trạng thái kết nối nhẹ (*Live / Reconnecting*) và giữ polling nền tần suất thưa hơn làm lớp dự phòng an toàn khi mạng chập chờn.
- **Ngoài phạm vi (Out-of-Scope):**
  - Redis Backplane / Azure SignalR Service cho cụm đa máy chủ (*multi-node scale-out*) ở giai đoạn hiện tại (thiết kế trừu tượng hóa qua `IRealtimeEventPublisher` để sẵn sàng mở rộng sau này).
  - Tính năng Chat trực tiếp (Live Chat) giữa khách hàng và lễ tân hoặc co-editing thời gian thực trên cùng 1 ô nhập liệu.
  - Đẩy thông báo ra ngoài trình duyệt khi đã đóng tab (Web Push / FCM / Mobile Push).
  - Thay đổi cấu trúc bảng CSDL nghiệp vụ (không cần thêm bảng lưu trữ lịch sử sự kiện SignalR — lịch sử thông báo vẫn do `AppCustomerNotifications` `RM-022` và `AppStaffNotifications` `RM-028` đảm nhiệm).

### 1.3. Nguyên tắc nghiệp vụ & Kiến trúc cốt lõi (Business Rules)

- **BR-001 (Xác thực & Cô lập Nhóm 100% tại Backend — Zero Client Trust):**
  - Kết nối SignalR bắt buộc xác thực bằng JWT Access Token hợp lệ (hỗ trợ truyền qua query string `access_token` cho WebSocket theo chuẩn ASP.NET Core SignalR); kết nối ẩn danh bị từ chối cho các nhóm nội bộ.
  - Khi client kết nối hoặc gửi yêu cầu đăng ký phạm vi cơ sở (`JoinHotelScope(hotelId)`), Backend **bắt buộc** tự xác minh `CurrentUser.Id`, `CurrentTenant.Id`, vai trò và `UserHotelAssignment` (tương tự `RM-006` / `RM-028`) trước khi thêm connection vào nhóm tương ứng (`host`, `tenant:{tenantId}`, `hotel:{hotelId}`, `role:{role}:hotel:{hotelId}`, `user:{userId}`).
  - Tuyệt đối không cho phép client tự truyền tên nhóm thô để nghe trộm dữ liệu của Tenant hoặc Cơ sở khác.
- **BR-002 (Phát Sự Kiện Sau Khi Commit — Post-Commit & Non-Blocking):**
  - Sự kiện thời gian thực chỉ được gửi ra SignalR **sau khi giao dịch CSDL (Unit of Work) đã commit thành công** (hoặc trong khối hậu xử lý an toàn sau `SaveChangesAsync`), đảm bảo màn hình nhận sự kiện gọi API tải lại sẽ luôn đọc được trạng thái mới nhất.
  - Mọi lỗi phát sinh từ tầng SignalR chỉ ghi log cảnh báo, **tuyệt đối không** làm lỗi hay rollback giao dịch nghiệp vụ chính.
- **BR-003 (Payload Gọn Nhẹ & Bảo Mật — Thin Signal, No PII Leak):**
  - Bản tin đẩy qua SignalR chỉ mang thông tin định danh và phân loại nhẹ: `eventType`, `module`, `tenantId?`, `hotelId?`, `entityId?`, `action`, `actorUserId?`, `occurredAtUtc`, và metadata tối giản không nhạy cảm (ví dụ `bookingStatus`, `roomOccupancyStatus`, `unreadDelta`).
  - Tuyệt đối không truyền mật khẩu, token, số CCCD/Passport đầy đủ, thông tin thẻ thanh toán hay ghi chú nhạy cảm qua payload SignalR; client dùng tín hiệu này để tải lại đúng phần dữ liệu cần thiết từ API được bảo vệ phân quyền hiện có.
- **BR-004 (Không Làm Gián Đoạn Người Dùng Đang Nhập Liệu — Non-Disruptive Refresh):**
  - Khi nhận nhiều sự kiện liên tiếp trong thời gian ngắn (ví dụ cập nhật giá hàng loạt hoặc thao tác đa phòng), client gom nhóm (*debounce* `250–400ms`) thành 1 lần gọi làm mới dữ liệu để tránh nháy màn hình và quá tải API.
  - Nếu người dùng đang mở Modal/Form nhập liệu (tạo đơn, chỉnh sửa khách, cài đặt giá), màn hình nền có thể tự cập nhật dữ liệu danh sách/KPI nhưng **không được tự ý xóa trắng hoặc đóng form người dùng đang nhập dở**.
- **BR-005 (Phục Hồi Trạng Thái Sau Mất Kết Nối & Polling Dự Phòng Thông Minh):**
  - Khi mạng bị gián đoạn và SignalR tự động kết nối lại thành công (`onreconnected`), client tự động đăng ký lại nhóm cơ sở hiện tại và kích hoạt 1 lượt đồng bộ lại dữ liệu cho màn hình đang mở + chuông thông báo để không bị lọt sự kiện trong thời gian mất mạng.
  - Khi SignalR đang ở trạng thái `Connected`, **tắt polling 60s** của chuông thông báo `RM-022` (Khách hàng) và `RM-028` (4 vai trò quản trị) để tối ưu tài nguyên, và **tự động bật lại polling 60s dự phòng** khi SignalR rơi vào trạng thái mất kết nối (`Reconnecting` / `Disconnected`). Riêng **Cảnh báo Trả phòng theo đồng hồ (`RM-020`)** vẫn duy trì chu kỳ 60s vì bản chất phụ thuộc vào mốc thời gian thực trôi qua (bên cạnh cập nhật tức thì khi có Check-in/Check-out/Late Check-out).
- **BR-006 (Tự Động Làm Mới Token Cho SignalR — RM-027 Integration):**
  - `accessTokenFactory` của SignalR Client lấy Access Token hiện hành từ `CustomAuthService`; nếu token sắp hết hạn hoặc kết nối bị `401 Unauthorized`, client chủ động gọi luồng làm mới token (`RM-027`) trước khi kết nối lại.
- **BR-007 (Thu Hồi Phiên Tức Thì Khi Bị Khóa & Tự Đồng Bộ Khi Đổi Quyền/Cơ Sở):**
  - Khi quản trị viên khóa tài khoản nhân sự (`StaffAccountLockChanged` với `isLocked = true`), ngoài việc thu hồi Refresh Token ở Backend (`RM-027`), hệ thống đẩy ngay sự kiện tới nhóm `user:{targetUserId}` để trình duyệt của tài khoản đó lập tức hiển thị thông báo bằng ngôn ngữ hiện tại và cưỡng chế đăng xuất về `/login`.
  - Khi phân quyền hoặc danh sách cơ sở phụ trách của nhân sự thay đổi (`StaffRolesOrHotelsChanged`), hệ thống đẩy sự kiện tới `user:{targetUserId}` để client **tự làm mới token/quyền và danh sách cơ sở (`PropertyContextService`) trong nền**; nếu cơ sở đang mở bị thu hồi quyền truy cập thì hiển thị thông báo rõ ràng và tự chuyển sang cơ sở hợp lệ khác (hoặc cưỡng chế đăng xuất nếu không còn cơ sở/quyền nào phù hợp với portal hiện tại).

---

## Clarifications

### Session 2026-12-14

- **Q1:** Khi có cập nhật thời gian thực từ SignalR, giao diện phản hồi theo cách nào? → **A:** Cập nhật âm thầm (*silent refresh*) danh sách/KPI/chuông kèm chấm trạng thái kết nối nhỏ (`Live` / `Đang kết nối lại`) trên Topbar; chỉ hiện toast nổi khi mất/phục hồi kết nối hoặc khi tài khoản bị khóa/thu hồi quyền cơ sở.
- **Q2:** Khi nhân sự đang trực tuyến bị thay đổi vai trò hoặc cơ sở phụ trách (không phải bị khóa tài khoản), hệ thống xử lý phiên làm việc thế nào? → **A:** Tự làm mới quyền & danh sách cơ sở trong nền (`PropertyContextService` + refresh token); nếu cơ sở đang xem bị thu hồi quyền thì thông báo rõ và tự chuyển sang cơ sở hợp lệ khác (hoặc đăng xuất nếu hết quyền).
- **Q3:** Xử lý polling 60s hiện có của các chuông thông báo (`RM-020`, `RM-022`, `RM-028`) thế nào khi SignalR hoạt động ổn định? → **A:** Tắt polling 60s của chuông thông báo `RM-022` & `RM-028` khi SignalR đang `Connected` (tự bật lại dự phòng 60s khi mất kết nối); giữ nguyên polling 60s cho cảnh báo theo đồng hồ `RM-020` (kết hợp nhận push tức thì khi Check-in/Check-out).

---

## 2. Ma Trận 8 Phân Hệ & Sự Kiện Thời Gian Thực (Real-Time Event Catalog)

| # | Phân hệ (`Module`) | Sự kiện (`RealtimeEventType`) | Điểm phát sinh Backend | Nhóm nhận (`Target Groups`) | Màn hình Angular tự cập nhật |
|---|---|---|---|---|---|
| 1 | **Quản lý đặt phòng** (`Bookings`) | `BookingCreated`, `BookingCancelled`, `BookingStatusChanged`, `BookingPaymentUpdated` | `CustomerBookingAppService`, `ManagerBookingAppService`, `BookingPaymentAppService`, `NoShowProcessingService`, `PendingPaymentExpirationWorker` | `hotel:{hotelId}`, `tenant:{tenantId}`, `user:{customerUserId}` | `/frontdesk/reservations`, `/frontdesk/room-timeline`, `/manager/bookings`, `/manager/room-timeline`, `/tenant/bookings`, `/my-bookings` |
| 2 | **Quản lý phòng** (`Rooms`) | `RoomStatusChanged` (`Occupied`/`Vacant`/`Dirty`/`Clean`), `RoomClosureChanged` | `ManagerRoomAppService`, `FrontdeskRoomRackAppService`, `FrontdeskReservationAppService`, `NoShowProcessingService` | `hotel:{hotelId}` | `/frontdesk/room-rack`, `/frontdesk/room-timeline`, `/manager/rooms`, `/manager/room-timeline` |
| 3 | **Quản lý nhận/trả phòng** (`StayOperations`) | `BookingCheckedIn`, `BookingCheckedOut`, `BookingStayExtended`, `BookingRoomAdded`, `BookingRoomChanged`, `LateCheckoutUpdated` | `FrontdeskReservationAppService`, `FrontdeskFolioAppService` | `hotel:{hotelId}`, `user:{customerUserId}` | `/frontdesk/reservations`, `/frontdesk/room-rack`, `/frontdesk/room-timeline`, `/frontdesk/folios`, `/manager/bookings`, `/my-bookings` |
| 4 | **Quản lý giá phòng** (`Pricing`) | `RoomPriceUpdated`, `RatePlanUpdated`, `HotelRatePlanUpdated` | `HotelRoomPricingAppService` / `ManagerPricingAppService`, `TenantRatePlanAppService`, `HotelRatePlanAppService` | `hotel:{hotelId}`, `tenant:{tenantId}` | `/manager/pricing`, `/manager/rate-plans`, `/tenant/rate-plans` |
| 5 | **Quản lý khách hàng** (`Guests`) | `GuestProfileUpdated` (hồ sơ khách lưu trú, xác minh CCCD/Passport, ghi chú) | `FrontdeskReservationAppService`, `FrontdeskGuestAppService`, `CustomerBookingAppService` | `hotel:{hotelId}` | `/frontdesk/reservations`, `/frontdesk/guests`, `/manager/bookings` |
| 6 | **Notification** (`Notifications`) | `StaffNotificationCreated`, `CustomerNotificationCreated`, `StayAlertUpdated` | `StaffNotificationPublisher`, `CustomerNotificationPublisher`, `FrontdeskReservationAppService` | `role:{targetRole}:hotel:{hotelId}` / `role:{targetRole}:tenant:{tenantId}` / `host` / `user:{targetUserId}` | Chuông & trang `/admin/notifications`, `/tenant/notifications`, `/manager/notifications`, `/frontdesk/notifications`, `/notifications` (Khách hàng), nút Cảnh báo `RM-020` |
| 7 | **Dashboard** (`Dashboard`) | `DashboardMetricsChanged` (hoặc tự phản ứng theo các sự kiện `Bookings`, `Rooms`, `StayOperations`, `Staff`) | Tự động đồng bộ theo các biến động đặt phòng, phòng, nhận/trả phòng, khách sạn, nhân sự | `hotel:{hotelId}`, `tenant:{tenantId}`, `host` | `/frontdesk/dashboard`, `/manager/dashboard`, `/tenant/dashboard`, `/admin/dashboard` |
| 8 | **Quản lý nhân viên** (`Staff`) | `StaffRolesOrHotelsChanged`, `StaffAccountLockChanged` | `TenantStaffAppService` / `IdentityUserAppService` / `SystemUserAppService` / `AuthAppService` | `tenant:{tenantId}`, `host`, `user:{targetUserId}` | `/tenant/staff`, `/admin/users`, và phiên đang đăng nhập của chính nhân sự bị tác động |

---

## 3. Kịch Bản Người Dùng & Kiểm Thử (User Scenarios & Testing)

### User Story 1 — Đồng Bộ Tức Thì Đặt Phòng, Phòng & Nhận/Trả Phòng tại Quầy Lễ Tân & Quản Lý (Priority: P1)

Khi một khách hàng đặt phòng trực tuyến (hoặc Hotel Manager tạo đơn trực tiếp / hủy đơn / xử lý No-Show), hoặc khi Lễ tân A thực hiện Check-in, Check-out, đổi phòng, đánh dấu phòng `Dirty`/`Clean` hay đóng phòng bảo trì, màn hình của Lễ tân B và Hotel Manager tại cùng cơ sở lập tức phản ánh dữ liệu mới trong vòng ≤ 2 giây mà không cần bấm F5.

**Lý do ưu tiên:** Đây là nhịp tim vận hành của khách sạn; ngăn chặn tình trạng 2 nhân sự thao tác đè lên cùng 1 phòng hoặc bỏ sót đơn khách vừa đặt.

**Kiểm thử độc lập:** Mở 2 cửa sổ trình duyệt: Cửa sổ 1 đăng nhập `Receptionist` (mở `/frontdesk/reservations` và `/frontdesk/room-rack`), Cửa sổ 2 đăng nhập `Customer` (đặt 1 phòng) hoặc `HotelManager` (tạo đơn trực tiếp / chuyển phòng bảo trì). Quan sát Cửa sổ 1 tự cập nhật danh sách đơn và trạng thái phòng trong ≤ 2 giây không cần tải lại trang.

**Kịch bản chấp nhận:**
1. **Given** Lễ tân đang mở `/frontdesk/reservations` của cơ sở A, **When** khách hàng đặt thành công 1 đơn mới tại cơ sở A hoặc Manager tạo đơn trực tiếp, **Then** đơn mới tự động xuất hiện trên danh sách của Lễ tân trong ≤ 2 giây.
2. **Given** Lễ tân A và Lễ tân B cùng mở `/frontdesk/room-rack` của cơ sở A, **When** Lễ tân A Check-in phòng `201` (chuyển sang `Occupied`) hoặc Check-out phòng `202` (chuyển sang `Vacant` + `Dirty`), **Then** sơ đồ phòng trên màn hình Lễ tân B tự động đổi màu & trạng thái tương ứng trong ≤ 2 giây.
3. **Given** Lễ tân đang mở `/frontdesk/reservations` của cơ sở B, **When** phát sinh sự kiện Booking/Room tại cơ sở A, **Then** màn hình cơ sở B không nhận được sự kiện và không bị gọi API thừa.

---

### User Story 2 — Đẩy Thông Báo Tức Thì Lên Chuông Thông Báo & Danh Sách Thông Báo (Priority: P1)

Khi phát sinh sự kiện tạo thông báo mới cho Khách hàng (`RM-022`) hoặc cho 4 vai trò Quản trị (`RM-028`), số đếm chưa đọc trên chuông thông báo tăng ngay lập tức và nếu người dùng đang mở trang danh sách thông báo (`/notifications`, `/frontdesk/notifications`, `/manager/notifications`, `/tenant/notifications`, `/admin/notifications`) thì mục mới xuất hiện ở đầu danh sách mà không cần chờ chu kỳ polling 60 giây.

**Lý do ưu tiên:** Giải quyết trực tiếp yêu cầu phản hồi tức thời cho chuông thông báo vừa xây dựng ở `RM-022` và `RM-028`.

**Kiểm thử độc lập:** Mở Cửa sổ 1 đăng nhập `Receptionist` cơ sở A, Cửa sổ 2 đăng nhập `HotelManager` cơ sở A. Lễ tân gửi 1 phiếu yêu cầu phê duyệt ngoại lệ → Chuông trên Topbar của `HotelManager` nhảy badge ngay trong ≤ 2 giây; sau khi `HotelManager` bấm Duyệt → Chuông trên Topbar của `Receptionist` nhảy badge ngay trong ≤ 2 giây.

**Kịch bản chấp nhận:**
1. **Given** Hotel Manager đang mở bất kỳ trang nào thuộc `/manager/*` tại cơ sở A, **When** Lễ tân gửi phiếu phê duyệt ngoại lệ mới tại cơ sở A, **Then** badge chưa đọc trên chuông thông báo của Hotel Manager tăng lên tức thì mà không cần tải lại trang.
2. **Given** Khách hàng đang đăng nhập trên Customer Portal, **When** Lễ tân xác nhận thu tiền tại quầy hoặc Check-in đơn của khách, **Then** chuông thông báo của đúng khách hàng đó cập nhật tức thì (khách hàng khác không nhận được).
3. **Given** System Admin đang mở `/admin/notifications`, **When** hệ thống ghi nhận sự kiện cấp Host (`TenantLifecycleChanged` / `EmailDeliveryFailed` / `RefreshTokenReuseDetected`), **Then** danh sách tự làm mới và hiển thị bản ghi mới nhất ở đầu trang.

---

### User Story 3 — Cập Nhật Dashboard KPI, Giá Phòng & Hồ Sơ Khách Hàng Thời Gian Thực (Priority: P1)

Khi có biến động về số phòng đang sử dụng / phòng trống / đơn mới / Check-in / Check-out, các thẻ KPI trên Dashboard (`/frontdesk/dashboard`, `/manager/dashboard`, `/tenant/dashboard`, `/admin/dashboard`) tự động cập nhật số liệu mới. Tương tự, khi giá phòng hoặc Rate Plan được cập nhật, hoặc thông tin khách hàng thay đổi (họ tên, SĐT, xác minh CCCD), màn hình liên quan tự động phản ánh bản mới nhất.

**Lý do ưu tiên:** Giúp quản lý và lễ tân luôn ra quyết định dựa trên số liệu công suất, giá bán và hồ sơ khách chính xác tại thời điểm hiện tại.

**Kiểm thử độc lập:** Mở `/manager/dashboard` ở Cửa sổ 1; ở Cửa sổ 2 thực hiện Check-in 1 phòng tại cơ sở đó → KPI `Phòng đang sử dụng` tăng thêm 1 và `Phòng trống` giảm 1 trên Cửa sổ 1 trong ≤ 2 giây. Mở `/manager/pricing` ở Cửa sổ 1 và cập nhật Rate Plan từ `/tenant/rate-plans` ở Cửa sổ 2 → màn hình giá tự động làm mới dữ liệu.

**Kịch bản chấp nhận:**
1. **Given** Hotel Manager đang xem `/manager/dashboard` của cơ sở A, **When** Lễ tân hoàn tất Check-in hoặc Check-out một đơn của cơ sở A, **Then** các chỉ số tổng số phòng, phòng đang sử dụng, phòng trống tự động cập nhật chính xác.
2. **Given** Manager đang mở `/manager/rate-plans` hoặc `/manager/pricing`, **When** Tenant Admin cập nhật chính sách/mở bán Rate Plan chuỗi hoặc Manager khác ghi đè giá ngày, **Then** bảng giá/danh sách Rate Plan tự động làm mới (nhưng không làm mất dữ liệu nếu người dùng đang mở modal sửa giá).
3. **Given** Lễ tân A đang xem danh sách đặt phòng hoặc danh sách khách lưu trú, **When** Lễ tân B cập nhật thông tin liên hệ hoặc xác minh CCCD của khách, **Then** thông tin khách trên màn hình Lễ tân A tự động cập nhật.

---

### User Story 4 — Đồng Bộ Phân Quyền Nhân Viên & Cưỡng Chế Đăng Xuất Khi Bị Khóa Tài Khoản (Priority: P2)

Khi Tenant Admin hoặc System Admin phân quyền lại, thay đổi cơ sở phụ trách, hoặc khóa/mở khóa tài khoản nhân viên, danh sách nhân sự trên các phiên quản trị cùng phạm vi tự động cập nhật; đồng thời nếu tài khoản nhân sự đang trực tuyến bị **khóa**, phiên làm việc của tài khoản đó nhận tín hiệu thời gian thực, hiển thị thông báo rõ ràng và lập tức đăng xuất về trang đăng nhập.

**Lý do ưu tiên:** Bảo vệ an toàn vận hành và ngăn nhân sự bị thu hồi quyền/khóa tài khoản tiếp tục thao tác trên phiên cũ.

**Kiểm thử độc lập:** Cửa sổ 1 đăng nhập tài khoản Lễ tân X; Cửa sổ 2 đăng nhập `TenantAdmin` mở `/tenant/staff` và bấm **Khóa tài khoản** Lễ tân X. Trong ≤ 2 giây, Cửa sổ 1 hiển thị thông báo tài khoản đã bị khóa và chuyển về `/login`, đồng thời không thể tiếp tục gọi API nghiệp vụ.

**Kịch bản chấp nhận:**
1. **Given** Nhân viên X đang đăng nhập trên hệ thống, **When** `TenantAdmin` hoặc `SystemAdmin` khóa tài khoản X, **Then** kết nối SignalR đẩy sự kiện `StaffAccountLockChanged` tới nhóm `user:{X}`, trình duyệt của X hiển thị thông báo và tự động đăng xuất ngay lập tức.
2. **Given** `TenantAdmin` đang mở `/tenant/staff`, **When** một tài khoản nhân sự bị khóa (thủ công hoặc do brute-force) hoặc được gán thêm cơ sở/vai trò từ phiên quản trị khác, **Then** bảng danh sách nhân viên tự động làm mới trạng thái mới nhất.
3. **Given** Nhân viên X đang trực tuyến được thay đổi danh sách cơ sở phụ trách hoặc vai trò, **When** sự kiện `StaffRolesOrHotelsChanged` gửi tới `user:{X}`, **Then** ứng dụng tự động làm mới ngữ cảnh cơ sở/quyền (hoặc nhắc người dùng cập nhật phiên) và điều chỉnh lại nhóm SignalR tương ứng.

---

### Các Trường Hợp Biên (Edge Cases)

1. **Chuyển đổi cơ sở trên Property Switcher (`PropertyContextService`):** Khi Manager/TenantAdmin chuyển từ cơ sở A sang cơ sở B, client tự động gọi rời nhóm `hotel:A` và tham gia nhóm `hotel:B` ngay trên cùng kết nối WebSocket mà không cần ngắt và tạo lại kết nối mới.
2. **Tài khoản cố gắng tham gia nhóm của cơ sở/Tenant không có quyền:** Nếu client gửi `JoinHotelScope(hotelIdC)` mà `CurrentUser` không được gán quyền với cơ sở C (theo `UserHotelAssignment` & `CurrentTenant`), Hub từ chối tham gia nhóm (throw `HubException` / trả về `false`) và ghi log cảnh báo bảo mật.
3. **Mất mạng tạm thời hoặc khởi động lại Backend:** SignalR Client tự động thử kết nối lại theo chiến lược lùi dần (`0s → 2s → 5s → 10s → 30s`). Ngay khi kết nối lại thành công, client tự tham gia lại đúng nhóm phạm vi hiện hành và kích hoạt đồng bộ lại màn hình đang mở + chuông thông báo.
4. **Access Token hết hạn trong lúc kết nối đang chạy:** Khi kết nối bị ngắt do hết hạn token hoặc trước khi reconnect, `accessTokenFactory` gọi luồng làm mới token (`RM-027`); nếu Refresh Token cũng hết hạn thì đóng kết nối sạch và chuyển luồng đăng xuất chuẩn.
5. **Bão sự kiện (Event Storm — ví dụ cập nhật giá 30 ngày hoặc gán 10 phòng):** Backend gom hoặc client debounce `300ms` theo từng nhóm sự kiện để đảm bảo mỗi màn hình chỉ thực hiện tối đa 1 lượt tải lại dữ liệu gọn nhẹ.
6. **Transaction Rollback ở Backend:** Nếu một nghiệp vụ lỗi và rollback sau khi dự định phát sự kiện, không có sự kiện thời gian thực nào được gửi ra client (nhờ cơ chế phát hậu commit `BR-002`).
7. **Mở nhiều tab cùng 1 tài khoản:** Mỗi tab giữ 1 kết nối độc lập vào cùng nhóm `user:{userId}` và `hotel:{hotelId}`; khi tài khoản bị khóa hoặc đăng xuất, mọi tab đều nhận sự kiện và đồng bộ trạng thái sạch.

---

## 4. Yêu Cầu Chức Năng (Functional Requirements)

- **FR-001 (Hợp đồng Sự kiện Thời gian thực Chuẩn hóa):** Định nghĩa enum `RealtimeEventType` và DTO `RealtimeEventMessage` (`EventType`, `Module`, `TenantId?`, `HotelId?`, `EntityId?`, `TargetRole?`, `ActorUserId?`, `Action?`, `OccurredAtUtc`, `Metadata` dạng từ điển giá trị gọn nhẹ không chứa dữ liệu nhạy cảm) trong tầng `BookingHotel.Domain.Shared/Realtime/`.
- **FR-002 (SignalR Hub Xác thực & Cô lập Nhóm tại Backend):** Xây dựng `BookingHotelRealtimeHub` ánh xạ tại endpoint `/signalr-hubs/realtime`:
  - Cấu hình `JwtBearerEvents.OnMessageReceived` trong `BookingHotelHttpApiHostModule` đọc `access_token` từ query string cho đường dẫn `/signalr-hubs/realtime`.
  - Cấu hình CORS hỗ trợ `AllowCredentials()` đúng với danh sách origin cho phép của Angular client.
  - Khi kết nối (`OnConnectedAsync`), tự động thêm connection vào nhóm `user:{userId}`, nhóm `tenant:{tenantId}` (nếu thuộc Tenant) hoặc `host` (nếu là Host `SystemAdmin`).
  - Cung cấp Hub method `JoinHotelScopeAsync(Guid hotelId)` và `LeaveHotelScopeAsync(Guid hotelId)`: chỉ thêm vào `hotel:{hotelId}` và các nhóm `role:{role}:hotel:{hotelId}` tương ứng với vai trò thực tế của người dùng **sau khi xác minh quyền truy cập cơ sở tại Backend**.
- **FR-003 (Dịch vụ Phát Sự Kiện Post-Commit & Non-Blocking):** Xây dựng interface `IRealtimeEventPublisher` (có bản triển khai `NullRealtimeEventPublisher` gắn `[Dependency(TryRegister = true)]` cho các project test/non-host và `SignalRRealtimeEventPublisher` trong `HttpApi` / `HttpApi.Host`) hỗ trợ phát tới `Host`, `Tenant`, `Hotel`, `RoleInHotel`, `RoleInTenant`, `User`. Đảm bảo phát sự kiện sau khi UoW commit (`IUnitOfWork.OnCompleted`) và bọc `try/catch` không bao giờ làm lỗi luồng nghiệp vụ chính.
- **FR-004 (Tích hợp Phát Sự Kiện cho Đủ 8 Phân Hệ Backend):** Gắn `IRealtimeEventPublisher` vào toàn bộ 8 phân hệ trong **Mục 2**:
  1. Đặt phòng (`CustomerBookingAppService`, `ManagerBookingAppService`, `BookingPaymentAppService`, `NoShowProcessingService`, `PendingPaymentExpirationWorker`),
  2. Phòng (`ManagerRoomAppService`, `FrontdeskRoomRackAppService`),
  3. Nhận/trả phòng (`FrontdeskReservationAppService`, `FrontdeskFolioAppService`),
  4. Giá phòng (`HotelRoomPricingAppService` / `ManagerPricingAppService`, `TenantRatePlanAppService`, `HotelRatePlanAppService`),
  5. Khách hàng (`FrontdeskReservationAppService` / `FrontdeskGuestAppService`),
  6. Thông báo (`StaffNotificationPublisher`, `CustomerNotificationPublisher`),
  7. Dashboard (phát kèm tín hiệu hoặc tái sử dụng trực tiếp các sự kiện Booking/Room/Stay/Hotel/Staff để cập nhật KPI),
  8. Nhân viên (`TenantStaffAppService` / `SystemUserAppService` / `AuthAppService`).
- **FR-005 (Dịch vụ SignalR Client Dùng Chung trên Angular):** Tạo `RealtimeConnectionService` dùng `@microsoft/signalr` tại `angular/src/app/shared/services/realtime/`:
  - Tự khởi động kết nối khi người dùng đăng nhập và ngắt kết nối sạch khi đăng xuất.
  - Tự động đồng bộ `JoinHotelScopeAsync` / `LeaveHotelScopeAsync` khi `PropertyContextService.currentHotelId()` thay đổi.
  - Phát `Observable<RealtimeEventMessage>` theo từng `module` / `eventType` kèm helper `onModules$(modules, debounceMs)` giúp các component đăng ký ngắn gọn và hủy sạch bằng `takeUntilDestroyed`.
  - Hỗ trợ tự động reconnect + phát tín hiệu `reconnected$` để các màn hình tự tải lại dữ liệu bỏ lỡ.
- **FR-006 (Tích hợp Cập nhật Tự Động trên Các Màn Hình Angular):** Kết nối `RealtimeConnectionService` vào các màn hình & thành phần tương ứng của cả 8 phân hệ:
  - Đặt phòng & Nhận/trả phòng: `/frontdesk/reservations`, `/frontdesk/room-timeline`, `/frontdesk/folios`, `/manager/bookings`, `/manager/room-timeline`, `/tenant/bookings`, `/my-bookings`.
  - Quản lý phòng: `/frontdesk/room-rack`, `/manager/rooms`.
  - Giá phòng & Rate Plan: `/manager/pricing`, `/manager/rate-plans`, `/tenant/rate-plans`.
  - Khách hàng: `/frontdesk/guests` (và chi tiết khách trên đặt phòng).
  - Thông báo: `BhRoleNotificationBellComponent`, `BhRoleNotificationListComponent`, `CustomerNotificationsBellComponent`, `CustomerNotificationsPageComponent`, `FrontdeskStayAlertsBellComponent`.
  - Dashboard: `/frontdesk/dashboard`, `/manager/dashboard`, `/tenant/dashboard`, `/admin/dashboard`.
  - Nhân viên & Bảo mật phiên: `/tenant/staff`, `/admin/users`, và listener toàn cục trong `AppComponent` / `CustomAuthService` xử lý cưỡng chế đăng xuất khi nhận `StaffAccountLockChanged` (`isLocked = true`) cho chính `CurrentUser`.
- **FR-007 (Chỉ Báo Trạng Thái Kết Nối, Cập Nhật Âm Thầm & Đa Ngôn Ngữ):**
  - Các màn hình nghiệp vụ cập nhật âm thầm (*silent refresh*) không gây rối bằng toast hàng loạt; hiển thị **chấm trạng thái kết nối nhỏ (`Live` / `Đang kết nối lại`)** trên Topbar các portal quản trị.
  - Chỉ hiển thị toast/cảnh báo nổi khi xảy ra sự kiện hệ thống trọng yếu: mất/phục hồi kết nối mạng, tài khoản bị khóa (`StaffAccountLockChanged`) hoặc cơ sở đang xem bị thu hồi quyền truy cập (`StaffRolesOrHotelsChanged`).
  - 100% nhãn trạng thái và thông báo sử dụng khóa bản địa hóa song ngữ VI/EN (`vi.json`, `en.json`, `fallback-localizations.ts`), không hardcode chuỗi hiển thị.
- **FR-008 (Kiểm Thử Tự Động):** Bổ sung Unit/Integration Tests cho:
  - Backend: kiểm tra quy tắc đặt tên nhóm, kiểm tra phân quyền `JoinHotelScopeAsync` (chặn truy cập chéo cơ sở/Tenant), kiểm tra phát sự kiện hậu commit và non-blocking resilience khi hub lỗi.
  - Frontend (Angular Vitest): kiểm tra `RealtimeConnectionService` (lọc sự kiện theo module, debounce, đổi cơ sở gọi Leave/Join, xử lý `StaffAccountLockChanged` buộc đăng xuất).

---

## 5. Thực Thể & Hợp Đồng Cốt Lõi (Key Contracts)

- **`RealtimeEventType` (Enum):** Tập hằng số định danh tường minh các sự kiện thuộc 8 phân hệ (`BookingCreated`, `BookingCancelled`, `BookingStatusChanged`, `BookingPaymentUpdated`, `RoomStatusChanged`, `RoomClosureChanged`, `BookingCheckedIn`, `BookingCheckedOut`, `BookingStayExtended`, `BookingRoomAdded`, `BookingRoomChanged`, `LateCheckoutUpdated`, `RoomPriceUpdated`, `RatePlanUpdated`, `HotelRatePlanUpdated`, `GuestProfileUpdated`, `StaffNotificationCreated`, `CustomerNotificationCreated`, `StayAlertUpdated`, `DashboardMetricsChanged`, `StaffRolesOrHotelsChanged`, `StaffAccountLockChanged`).
- **`RealtimeEventMessage` (DTO):** Bản tin gọn nhẹ gửi qua SignalR gồm `EventType`, `Module`, `TenantId?`, `HotelId?`, `EntityId?`, `TargetRole?`, `ActorUserId?`, `Action?`, `OccurredAtUtc`, `Metadata`.
- **`RealtimeGroupNames` (Helper chuẩn hóa):** Quy ước đặt tên nhóm duy nhất ở Backend (`host`, `tenant:{tenantId}`, `hotel:{hotelId}`, `role:{role}:hotel:{hotelId}`, `role:{role}:tenant:{tenantId}`, `user:{userId}`).

---

## 6. Tiêu Chí Thành Công (Success Criteria)

- **SC-001 (Độ trễ thời gian thực):** Trong điều kiện mạng nội bộ/chuẩn, mọi biến động thuộc 8 phân hệ đều được đẩy và hiển thị cập nhật trên các trình duyệt cùng phạm vi trong **≤ 2 giây** mà không cần tải lại trang.
- **SC-002 (Cách ly bảo mật 100%):** Không có bất kỳ sự kiện nào bị rò rỉ chéo giữa các Tenant, giữa các cơ sở khách sạn mà người dùng không được phân công, hoặc giữa các Khách hàng khác nhau.
- **SC-003 (An toàn giao dịch & Không làm gián đoạn):** Giả lập lỗi tại SignalR Hub không làm thất bại bất kỳ thao tác đặt phòng, thanh toán, Check-in/Check-out hay cập nhật giá nào; khi transaction bị rollback, client không nhận được sự kiện giả.
- **SC-004 (Trải nghiệm nhập liệu ổn định):** Khi có sự kiện thời gian thực đến trong lúc người dùng đang mở Modal/Form nhập liệu, dữ liệu đang nhập không bị xóa mất hoặc đóng đột ngột.
- **SC-005 (Bảo mật khóa tài khoản tức thì):** Khi quản trị viên khóa một tài khoản nhân sự đang trực tuyến, phiên của nhân sự đó bị cưỡng chế đăng xuất trong **≤ 2 giây** kèm thông báo đúng ngôn ngữ VI/EN.
- **SC-006 (Chất lượng kiểm thử & Build):** Backend build **0 Errors, 0 Warnings**, Angular `ngc --noEmit` **0 Errors**, toàn bộ bộ test Backend và Angular Vitest (bao gồm test mới của `RM-029`) đạt **100% PASS**.
