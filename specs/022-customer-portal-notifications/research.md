# Research & Architectural Decisions: Hệ Thống Thông Báo Cho Trang Khách Hàng (RM-022)

**Feature**: `022-customer-portal-notifications`  
**Date**: 2026-12-08  
**Spec**: [spec.md](./spec.md)

---

## Decision 1: Lưu trữ cấp Host (không gắn `IMultiTenant`) để Tổng hợp Liên chuỗi

- **Decision**: Thực thể `CustomerNotification` kế thừa `CreationAuditedAggregateRoot<Guid>` (KHÔNG triển khai `IMultiTenant`), lưu `CustomerUserId` (`Guid`, bắt buộc) làm khóa phân vùng chủ sở hữu và lưu `HotelTenantId` (`Guid?`) cùng `HotelId` (`Guid?`) như metadata tham chiếu.
- **Rationale**:
  - Trong kiến trúc `BookingHotel`, khách hàng (`Customer`) là tài khoản dùng chung toàn nền tảng và đặt phòng xuyên suốt nhiều chuỗi khách sạn (nhiều Tenant) — tương tự cách `CustomerBookingAppService` truy vấn `/my-bookings`.
  - Việc lưu `CustomerNotification` ở cấp Host giúp mọi truy vấn chuông thông báo, đếm chưa đọc và Trung tâm Thông báo chạy trực tiếp qua 1 truy vấn có index `(CustomerUserId, IsRead, CreationTime DESC)` mà không cần tắt bộ lọc `IMultiTenant`, đồng thời bảo đảm tuyệt đối cô lập chủ sở hữu qua điều kiện `CustomerUserId == CurrentUser.GetId()` (BR-001).
- **Alternatives considered**:
  - Gắn `IMultiTenant` trên `CustomerNotification` → Bị loại vì buộc phải tắt `IMultiTenant` ở mọi API đọc của khách hàng và phức tạp hóa việc gộp phân trang/đếm số chưa đọc xuyên chuỗi.

---

## Decision 2: Đa ngôn ngữ Động bằng Localization Keys + JSON Parameters

- **Decision**: Mỗi bản ghi `CustomerNotification` lưu `TitleKey` (ví dụ `CustomerNotification:Title:ExtendStayConfirmed`), `MessageKey` (`CustomerNotification:Message:ExtendStayConfirmed`) và `ParametersJson` (JSON các giá trị công khai như `bookingCode`, `hotelName`, `newCheckOutDate`, `additionalAmount`, `roomNumbers`). Khi trả DTO về Frontend, Backend định dạng `Title` và `Message` bằng `IStringLocalizer<BookingHotelResource>` theo `CultureInfo.CurrentUICulture` hiện hành (từ header `Accept-Language`).
- **Rationale**:
  - Tuân thủ tuyệt đối Hiến pháp Mục V (Zero Hardcoded / Fixed Text) và BR-004: khi khách hàng chuyển đổi ngôn ngữ Việt ↔ Anh, cả các thông báo cũ đã tạo từ tuần trước lập tức hiển thị đúng ngôn ngữ mới mà không bị trộn ngôn ngữ.
  - Dữ liệu lưu trong `ParametersJson` được kiểm duyệt ngay tại tầng Domain Service nên không thể rò rỉ ghi chú nội bộ nhân viên hay thông tin phiếu duyệt ngoại lệ (BR-002).
- **Alternatives considered**:
  - Lưu trực tiếp chuỗi `Title` và `Message` đã dịch sẵn tại thời điểm tạo → Bị loại vì khi khách đổi ngôn ngữ VI ↔ EN các thông báo cũ vẫn kẹt ở ngôn ngữ cũ (vi phạm EC-02 & SC-006).

---

## Decision 3: Mô hình Kết hợp (Event-Driven Persistence + On-Demand Idempotent Reminders)

- **Decision**:
  1. **21 sự kiện vòng đời (Booking, Payment, Stay)**: Được phát sinh thông qua `ICustomerNotificationPublisher` (đăng ký trong tầng Domain/Application) tại các điểm kết thúc nghiệp vụ của `CustomerBookingAppService`, `BookingPaymentAppService`, `PendingPaymentExpirationWorker`, `FrontdeskReservationAppService`, `ManagerBookingAppService` và `RoomClosure` (Emergency Closure). Mọi lời gọi phát sinh thông báo chạy trong một Unit of Work độc lập (`RequiresNew`) được bọc `try/catch` có ghi `ILogger.LogWarning` để **tuyệt đối không chặn hoặc hoàn tác giao dịch lõi** (BR-006).
  2. **3 sự kiện nhắc lịch chủ động theo thời gian (`PendingPaymentExpiringSoon ≤ 30p`, `UpcomingCheckIn ≤ 24h`, `UpcomingCheckOut ≤ 2h`)**: Được đánh giá idempotent theo `Hotel.TimeZoneId` trong `CustomerNotificationReminderDomainService` mỗi khi khách hàng gọi API lấy danh sách hoặc đếm số chưa đọc (có giới hạn tần suất kiểm tra theo bộ nhớ đệm hoặc kiểm tra nhẹ chỉ trên các đơn `PendingPayment`/`Confirmed`/`CheckedIn` thuộc `CurrentUser.Id`).
  3. **Chống trùng lặp tuyệt đối (BR-003)**: Mỗi thông báo có `DeduplicationKey` duy nhất trong phạm vi `CustomerUserId` (được bảo vệ bằng Unique Filtered Index `UX_AppCustomerNotifications_User_DedupKey` trên `(CustomerUserId, DeduplicationKey) WHERE DeduplicationKey IS NOT NULL`).
- **Rationale**:
  - Không cần dựng thêm hạ tầng scheduler phức tạp hay SignalR server; phản hồi tức thời dưới 5 giây cho mọi sự kiện nghiệp vụ (SC-001) và đảm bảo 0% thông báo trùng lặp kể cả khi gọi đồng thời từ nhiều tab (SC-002).
  - Với nhắc lịch trả phòng (`UpcomingCheckOut`), `DeduplicationKey` gắn kèm mốc ngày/giờ trả dự kiến hiện hành (`upcoming-checkout:{bookingId}:{yyyyMMddHHmm}`) nên khi Lễ tân gia hạn hoặc duyệt Late Check-out sẽ tự động nhắc lại đúng mốc mới mà không lặp mốc cũ (EC-07).
- **Alternatives considered**:
  - Chỉ dùng Background Worker quét toàn bộ DB mỗi phút cho toàn hệ thống → Bị loại vì tốn tài nguyên truy vấn toàn bảng `Bookings` liên tục cho cả những khách không online và vẫn có độ trễ chu kỳ worker.

---

## Decision 4: Điều phối Hiển thị Chuông theo Vai trò trên `CustomerLayoutComponent`

- **Decision**: Tại `CustomerLayoutComponent`, hiển thị thành phần chuông dựa vào vai trò của tài khoản đang đăng nhập (FR-001 & Clarifications Q3):
  - `isAuthenticated && !hasManagementRole` (tài khoản `Customer`): hiển thị `<bh-customer-notifications-bell>`.
  - `isAuthenticated && isReceptionist` (vai trò `Receptionist`): ẩn chuông khách hàng và hiển thị `<bh-frontdesk-stay-alerts-bell [hotelId]="receptionistHotelId()">` (tái sử dụng trực tiếp component từ RM-020; tự tải danh sách cơ sở phụ trách qua `FrontdeskService.getAssignedHotels()` và chọn cơ sở mặc định/đang lưu).
  - `isAuthenticated && hasManagementRole && !isReceptionist` (`SystemAdmin`, `TenantAdmin`, `HotelManager`): ẩn chuông khách hàng (không hiển thị chuông vì các vai trò này chưa có chuông riêng).
  - `!isAuthenticated` (khách vãng lai): ẩn chuông.
- **Rationale**:
  - Đáp ứng chính xác quyết định làm rõ Q3 của người dùng mà không trùng lặp mã nguồn hay tự ý mở rộng phạm vi sang xây dựng hệ thống thông báo mới cho Admin/Manager.
  - Phối hợp trạng thái mở menu (`isNotificationMenuOpen`) vào `[class.has-open-menu]` trên `<header>` để giữ z-index mượt mà giống `isUserMenuOpen` và `isLangMenuOpen`.
- **Alternatives considered**:
  - Tạo một wrapper component gộp chung logic API của cả Customer và Receptionist → Bị loại vì vi phạm tách biệt trách nhiệm và trộn lẫn dữ liệu nội bộ Lễ tân với dữ liệu Khách hàng.

---

## Decision 5: Điều hướng sâu `/my-bookings?bookingId=...` & Chính sách Không Xóa Thông báo

- **Decision**:
  - Mọi thông báo gắn `BookingId` đều có đích điều hướng thống nhất là `/my-bookings` với query param `bookingId={bookingId}` (Clarifications Q1).
  - `MyBookingsComponent` lắng nghe `ActivatedRoute.queryParamMap`; khi có `bookingId`, tự động gọi `openDetail(bookingId)` để mở modal chi tiết đúng đơn đó (vốn đã hiển thị đầy đủ trạng thái mới nhất, nút Thanh toán ngay, lịch sử gia hạn/thêm phòng/hoàn tiền), sau đó xóa nhẹ query param trên URL (`replaceUrl: true`) để khi đóng modal không bị mở lại ngoài ý muốn.
  - Không cung cấp API hay nút xóa thông báo (Clarifications Q4); chỉ cung cấp `MarkAsRead` và `MarkAllAsRead`.
- **Rationale**:
  - Tránh hoàn toàn tình trạng khách bấm vào thông báo cũ (như "Chờ thanh toán") nhưng đơn đã thanh toán xong hoặc đã hủy dẫn tới trang xác nhận lỗi thời.
  - Bảo toàn lịch sử đối soát giao dịch và lưu trú 100%.
- **Alternatives considered**:
  - Điều hướng khác nhau tùy trạng thái (`/booking/confirmation/:id` vs `/my-bookings`) → Bị loại vì dễ lệch trạng thái khi đơn thay đổi sau thời điểm tạo thông báo.

---

## Decision 6: Đồng bộ Định kỳ 60 giây + Refresh Bus Tức thời

- **Decision**:
  - Tạo `CustomerNotificationsRefreshService` (`providedIn: 'root'`) phát tín hiệu `refresh$` tương tự `FrontdeskAlertsRefreshService` (RM-020).
  - `CustomerNotificationsBellComponent` đăng ký `merge(timer(0, 60000), refreshBus.refresh$)` kết hợp kiểm tra `document.visibilityState === 'visible'` để chỉ gọi `GET /api/app/customer-notifications/unread-count` khi tab đang hoạt động, bỏ qua lỗi mạng tạm thời êm ái (`catchError(() => of(null))`, EC-05).
  - Kích hoạt `refreshBus.triggerRefresh()` ngay sau khi tạo đơn (`BookingCheckoutComponent`), hoàn tất/quay về từ thanh toán (`BookingPaymentReturnComponent`, `SimulatedPaymentGatewayComponent`) và hủy đơn (`MyBookingsComponent`).
- **Rationale**:
  - Nhất quán 100% với mẫu thiết kế đã kiểm chứng của `RM-020`, nhẹ tải máy chủ và cập nhật tức thời dưới 5 giây cho các hành động do chính khách thực hiện (SC-001).
- **Alternatives considered**:
  - Thêm SignalR Hub mới chỉ cho chuông thông báo → Bị loại vì tăng độ phức tạp hạ tầng/auth WebSocket vượt quá nhu cầu phiên bản đầu (Assumptions 5.1).
