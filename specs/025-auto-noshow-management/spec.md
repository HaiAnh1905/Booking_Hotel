# Feature Specification: Tự Động Hóa Xử Lý No-Show, Giải Phóng Phòng & Khôi Phục Có Kiểm Soát (RM-025)

**Feature Branch**: `025-auto-noshow-management`  
**Created**: 2026-12-09  
**Status**: Draft  
**Roadmap Item**: `RM-025` (Wave 1 — Vận hành nâng cao)  
**Dependencies**: `RM-008`, `RM-012`, `RM-016`, `RM-018`, `RM-022`, `RM-023`, `RM-024`

---

## 1. Bối cảnh & Mục tiêu

Hiện tại, hệ thống mới chỉ dừng ở cảnh báo thụ động và thao tác đánh dấu No-Show thủ công của **Hotel Manager** (`ManagerBookingAppService.MarkNoShowAsync`). Khi không có quản lý bấm tay:
- Các đơn `Confirmed` quá hạn nhận phòng vẫn giữ nguyên `RoomAssignment.IsActive = true`, khiến phòng vật lý và tồn kho hạng phòng bị giữ oan không thể mở bán lại.
- Lễ tân trực quầy không có quyền chủ động xác nhận No-Show dù là người trực tiếp theo dõi khách đến/không đến.
- Phí phạt No-Show chưa tính tự động theo chính sách **Rate Plan tại thời điểm đặt phòng** (snapshot), chưa có lịch sử kiểm toán thống nhất và chưa có quy trình an toàn khi khách đặt nhiều đêm (ví dụ `09/12 → 12/12`) vắng mặt đêm đầu nhưng bất ngờ xuất hiện vào ngày hôm sau (`10/12`).

**RM-025** chuẩn hóa toàn diện quy trình No-Show theo chuẩn vận hành khách sạn hiện đại:
1. **Hotel Manager** cấu hình **giờ No-show Cut-off** (thời hạn nhận phòng cuối cùng) & bật/tắt tự động xử lý No-Show theo múi giờ từng cơ sở (`Hotel.TimeZoneId`).
2. **Receptionist** có quyền chủ động xác nhận No-Show thủ công tại quầy; đồng thời **Hệ thống (`AutoNoShowWorker`)** tự động xử lý các Booking quá giờ cắt.
3. **Giải phóng phòng an toàn**: chỉ giải phóng phòng thuộc Booking chưa Check-in, tính lại trạng thái phòng ngay lập tức.
4. **Tính phí No-Show tự động theo chính sách Rate Plan snapshot tại thời điểm đặt phòng**, đồng bộ `Folio` và trạng thái hoàn tiền/công nợ.
5. **Thông báo khách hàng** qua Email (`RM-023`) và In-App (`RM-022`) sau khi xác nhận No-Show.
6. **Lưu lịch sử kiểm toán đầy đủ** (người thực hiện, thời gian, phí phạt, phòng giải phóng, kết quả xử lý).
7. **Bảo vệ tình huống khách xuất hiện muộn ngày hôm sau (`10/12` cho đơn `09/12 → 12/12`)**: chặn tuyệt đối Check-in trực tiếp trên đơn `NoShow`, cung cấp quy trình **Khôi phục Booking (Reinstate)** có kiểm tra tồn kho thực tế & phân quyền phê duyệt, hoặc hướng dẫn Lễ tân đặt lại đơn mới.

---

## 2. User Scenarios & Testing *(mandatory)*

### User Story 1 — Hotel Manager cấu hình giờ No-show Cut-off tại Hồ sơ Khách sạn (Priority: P1)

Hotel Manager truy cập `/manager/hotel-profile` để thiết lập chính sách No-Show riêng cho cơ sở phụ trách: bật/tắt chế độ tự động xử lý No-Show (`AutoNoShowEnabled`), chọn thời hạn nhận phòng cuối cùng (**No-show Cut-off**, hỗ trợ mốc trong ngày nhận phòng như `22:00`, `23:59` hoặc mốc rạng sáng hôm sau theo chuẩn Night Audit như `02:00`, `06:00` của ngày `CheckInDate + 1`).

**Why this priority**: Mọi tính toán quá hạn cho cả Worker tự động lẫn cảnh báo/kiểm tra thủ công đều dựa vào mốc giờ cắt cấu hình theo từng khách sạn và múi giờ `Hotel.TimeZoneId`.

**Independent Test**: Đăng nhập `HotelManager` → mở `/manager/hotel-profile` → bật `AutoNoShowEnabled`, chọn mốc cắt `23:59` cùng ngày nhận phòng (hoặc `06:00` ngày hôm sau) → Lưu → tải lại trang xác nhận dữ liệu lưu bền vững và Receptionist không có quyền thay đổi cấu hình này (`403`).

**Acceptance Scenarios**:
1. **Given** Hotel Manager đang mở `/manager/hotel-profile` của khách sạn mình quản lý, **When** cấu hình `AutoNoShowEnabled = true`, `NoShowCutoffTime = 23:59`, `NoShowCutoffNextDay = false` và bấm Lưu, **Then** hệ thống lưu thành công và áp dụng ngay cho chu kỳ quét kế tiếp.
2. **Given** Hotel Manager chọn mốc cắt rạng sáng hôm sau (`NoShowCutoffNextDay = true`, `NoShowCutoffTime = 06:00`), **When** đơn có `CheckInDate = 09/12/2026`, **Then** thời điểm cắt No-Show được tính chính xác là `06:00 ngày 10/12/2026` theo `Hotel.TimeZoneId`.
3. **Given** Hotel Manager tắt `AutoNoShowEnabled = false`, **When** quá giờ cắt, **Then** Worker tự động không chuyển trạng thái đơn của khách sạn đó, nhưng Lễ tân/Manager vẫn thấy cảnh báo quá hạn và có thể xác nhận No-Show thủ công.

---

### User Story 2 — Receptionist chủ động xác nhận No-Show thủ công tại Quầy Lễ tân (Priority: P1)

Khi đã quá giờ nhận phòng tiêu chuẩn (hoặc quá giờ cắt No-Show) mà khách không xuất hiện và không liên hệ, Receptionist tại `/frontdesk/reservations` (hoặc chi tiết đơn) có thể chủ động bấm **Đánh dấu No-Show**, xem trước mức phí phạt No-Show được Backend tính sẵn theo chính sách Rate Plan tại thời điểm đặt phòng, nhập ghi chú/lý do xác nhận và hoàn tất.

**Why this priority**: Lễ tân là người trực tiếp vận hành quầy; trao quyền xác nhận No-Show thủ công giúp giải phóng phòng kịp thời cho khách walk-in mà không bị tắc chờ Manager.

**Independent Test**: Đăng nhập `Receptionist` → mở đơn `Confirmed` chưa Check-in đã đến/quá ngày nhận phòng → bấm **Xác nhận No-Show** → xem trước phí phạt theo Rate Plan & phòng sẽ giải phóng → nhập lý do → Xác nhận → kiểm tra đơn chuyển `NoShow`, phòng trả về trống, có Audit Log ghi tên Receptionist, khách nhận được Email & thông báo In-App.

**Acceptance Scenarios**:
1. **Given** đơn `Confirmed` chưa Check-in, **When** Receptionist mở modal xác nhận No-Show, **Then** hệ thống hiển thị bản xem trước (*Preview*) từ Backend gồm: chính sách Rate Plan snapshot, phí phạt No-Show dự kiến, số tiền hoàn dự kiến (nếu đã thanh toán dư), và danh sách phòng vật lý sẽ được giải phóng.
2. **Given** Receptionist nhập lý do xác nhận hợp lệ và bấm Xác nhận, **When** Backend xử lý thành công, **Then** `BookingStatus` chuyển `NoShow`, toàn bộ `RoomAssignment` đang `IsActive` bị giải phóng (`IsActive = false`), `Room.OccupancyStatus` được tính lại, `Folio` đồng bộ, ghi `StayOperationAuditLog` ghi rõ tên Receptionist, và gửi Email + In-App notification `BookingMarkedNoShow` tới khách.
3. **Given** đơn đã ở trạng thái `CheckedIn`, `Completed`, `Cancelled` hoặc `NoShow`, **When** gọi API đánh dấu No-Show, **Then** Backend từ chối bằng lỗi nghiệp vụ rõ ràng và **không** giải phóng bất kỳ phòng nào.
4. **Given** Receptionist không có quyền duyệt ngoại lệ (`Bookings.ApproveException`), **When** xác nhận No-Show thủ công, **Then** Receptionist chỉ được áp dụng mức phí phạt chuẩn do Backend tính từ Rate Plan (không tự miễn phạt `WaivePenalty`); việc miễn/điều chỉnh phạt vẫn thuộc quyền Hotel Manager.

---

### User Story 3 — Hệ thống tự động xử lý No-Show quá hạn & giải phóng phòng (`AutoNoShowWorker`) (Priority: P1)

Hệ thống chạy tiến trình nền định kỳ quét các khách sạn có `AutoNoShowEnabled = true`. Mọi đơn `Confirmed` chưa Check-in đã vượt quá thời điểm **No-show Cut-off** theo múi giờ `Hotel.TimeZoneId` (và không có cờ giữ phòng báo đến muộn còn hiệu lực) sẽ được hệ thống tự động chuyển sang `NoShow`, tính phí phạt theo Rate Plan, giải phóng phòng, đồng bộ Folio, lưu Audit Log và gửi Email thông báo cho khách hàng.

**Why this priority**: Đây là trọng tâm cốt lõi giải quyết lỗ hổng phòng bị giữ oan khi không có nhân sự thao tác tay.

**Independent Test**: Tạo đơn `Confirmed` có `CheckInDate` đã qua mốc No-show Cut-off của khách sạn (`AutoNoShowEnabled = true`) và đã gán phòng `201` → chạy 1 chu kỳ `AutoNoShowWorker` → kiểm tra Booking tự chuyển `NoShow`, phòng `201` giải phóng về `Vacant`, phí phạt khớp Rate Plan, có Audit Log với `Actor = System`, có bản ghi Outbox Email `BookingMarkedNoShow` trong `AppCustomerEmailLogs`.

**Acceptance Scenarios**:
1. **Given** đơn `Confirmed` chưa Check-in có mốc cắt No-Show `< hotelNow`, **When** `AutoNoShowWorker` chạy chu kỳ quét, **Then** Worker khóa theo `BookingId` (`IStayInventoryLockProvider`), kiểm tra lại trạng thái mới nhất trong DB (`Confirmed` & chưa `ActualCheckInTime`), rồi tự động chuyển `NoShow`, giải phóng phòng, tính phí phạt theo Rate Plan, đồng bộ `Folio`, ghi Audit Log (`System`) và phát Email + In-App notification.
2. **Given** Lễ tân vừa hoàn tất Check-in cho đơn đúng lúc Worker đang quét, **When** Worker vào khóa `BookingId` và đọc lại đơn, **Then** thấy đơn đã là `CheckedIn` nên bỏ qua an toàn, tuyệt đối không chuyển `NoShow` và không giải phóng phòng.
3. **Given** đơn đã được xử lý No-Show ở chu kỳ trước, **When** Worker chạy lại ở chu kỳ tiếp theo, **Then** thao tác hoàn toàn bất biến (*idempotent*), không tạo trùng Audit Log và không gửi trùng Email.
4. **Given** một đơn bị lỗi dữ liệu cục bộ trong batch, **When** Worker xử lý nhiều đơn cùng lúc, **Then** lỗi được log cô lập và không làm gián đoạn việc xử lý các đơn quá hạn khác.

---

### User Story 4 — Chặn Check-in đơn `NoShow` & Quy trình Khôi phục Booking có Kiểm soát khi Khách bất ngờ xuất hiện ngày hôm sau (Priority: P1)

Giả sử khách đặt phòng `09/12 → 12/12`, không đến ngày `09/12` và đơn đã bị chuyển sang `NoShow` (thủ công hoặc tự động) và phòng đã giải phóng. Đến ngày `10/12`, khách bất ngờ xuất hiện tại quầy muốn nhận phòng.
- Hệ thống **chặn tuyệt đối Check-in trực tiếp** trên đơn `NoShow`.
- Tại chi tiết đơn `NoShow`, Lễ tân có thể bấm **Kiểm tra khôi phục Booking (Reinstate)** cho quãng lưu trú còn lại (`10/12 → 12/12`):
  - Backend kiểm tra tồn kho thực tế của hạng phòng gốc cho khoảng `today → originalCheckOutDate` (nếu `today < originalCheckOutDate`).
  - Nếu **còn phòng trống**:
    - Người có quyền phê duyệt ngoại lệ (`Hotel Manager` / `Bookings.ApproveException`) có thể **Khôi phục Booking** trực tiếp về `Confirmed` (đồng bộ lại trạng thái phạt/công nợ và ghi Audit Log), sau đó Lễ tân thực hiện gán phòng & Check-in bình thường.
    - **Receptionist** không có quyền duyệt ngoại lệ sẽ gửi **Phiếu yêu cầu Khôi phục No-Show** (`OperationalApprovalTicket`, loại `NoShowReinstate`) tới Hotel Manager tại `/manager/approvals`; khi Manager duyệt, Backend kiểm tra lại tồn kho lần cuối và tự động khôi phục Booking về `Confirmed`.
  - Nếu **hết phòng trống** hoặc đã qua ngày `CheckOutDate`: hệ thống báo rõ không đủ phòng để khôi phục và hiển thị lối tắt để Lễ tân kiểm tra hạng phòng khác / tạo đơn đặt mới.

**Why this priority**: Đây là tình huống thực tế cực kỳ hay gặp với đơn nhiều đêm; nếu không có luồng chặn Check-in & khôi phục kiểm tra tồn kho, khách sạn rất dễ bị overbooking (bán trùng phòng) hoặc mất khách oan.

**Independent Test**:
- Case 1 (Chặn Check-in): Gọi API Check-in trên đơn `NoShow` → trả lỗi `BookingHotel:CannotCheckInNoShowBooking`.
- Case 2 (Khôi phục khi còn phòng): Đơn `09/12 → 12/12` đang `NoShow`, ngày hiện tại `10/12`, hạng phòng gốc còn ≥ `RoomsCount` phòng trống cho `10/12 → 12/12` → Receptionist gửi yêu cầu khôi phục → Manager duyệt tại `/manager/approvals` → đơn trở về `Confirmed`, `RoomAssignmentStatus = Unassigned`, ghi Audit Log `NoShowReinstated` → Lễ tân gán phòng trống mới & Check-in thành công.
- Case 3 (Hết phòng): Khi hạng phòng gốc đã kín lịch cho `10/12 → 12/12` → Kiểm tra khôi phục trả về `IsAvailable = false` và chặn khôi phục để tránh overbooking.

---

### User Story 5 — Tính phí No-Show theo Chính sách Rate Plan Snapshot, Đồng bộ Folio & Tra cứu Lịch sử Kiểm toán (Priority: P2)

Mọi lần xử lý No-Show (Tự động bởi hệ thống, Thủ công bởi Receptionist, hoặc Thủ công/Miễn phạt bởi Hotel Manager) đều áp dụng cùng một bộ quy tắc tính phí No-Show duy nhất tại Domain Service dựa trên chính sách Rate Plan đã chụp lúc đặt phòng (`PricingSnapshotJson`), đồng bộ vào `Folio`, và lưu vết đầy đủ vào `StayOperationAuditLog` để Manager tra cứu tại nhật ký vận hành.

**Why this priority**: Đảm bảo tính nhất quán tài chính (Single Source of Truth) giữa Lễ tân, Quản lý, Khách hàng và Báo cáo thất thoát No-Show (`ManagerReportAppService`).

**Independent Test**:
- Đơn dùng Rate Plan **Không hoàn hủy** (`IsRefundable = false`, `TotalAmount = 3.000.000 ₫`, đã trả `3.000.000 ₫`) → No-Show tính `PenaltyAmount = 3.000.000 ₫`, `RefundDue = 0 ₫`.
- Đơn dùng Rate Plan **Hoàn hủy linh hoạt** (`IsRefundable = true`, 3 đêm `1.000.000 ₫/đêm`, đã trả `3.000.000 ₫`) → No-Show tính `PenaltyAmount = 1.000.000 ₫` (đêm đầu tiên), `RefundDue = 2.000.000 ₫` (`PendingRefund`).
- Kiểm tra bảng `StayOperationAuditLog` ghi đủ: người thực hiện (`ActorUserName` / `System`), thời gian, phí phạt, số tiền hoàn, danh sách phòng đã giải phóng và kết quả xử lý.

---

### Edge Cases

- **EC-01 — Đơn đã Check-in hoặc đang Check-in đồng thời**: Bắt buộc khóa `IStayInventoryLockProvider.AcquireBookingLockAsync(bookingId)` và kiểm tra lại `BookingStatus == Confirmed && ActualCheckInTime == null` bên trong khóa. Tuyệt đối không giải phóng phòng của đơn đã Check-in.
- **EC-02 — Đơn nhiều phòng (`RoomsCount > 1`, `RM-018`)**: Khi đơn `Confirmed` chuyển `NoShow`, giải phóng toàn bộ `N` bản ghi `RoomAssignment` đang `IsActive` của đơn đó và tính lại `OccupancyStatus` cho tất cả các phòng vật lý liên quan.
- **EC-03 — Đơn PayAtHotel chưa thanh toán trước (`TotalPaidAmount == 0`)**: Phí phạt No-Show vẫn được tính và lưu `PenaltyAmount` theo Rate Plan (để ghi nhận thống kê thất thoát/báo cáo No-Show), `RefundDue = 0`, không đánh dấu nhầm `PaymentStatus = Refunded`.
- **EC-04 — Đơn cũ không có `PricingSnapshotJson` hoặc `DailyPrices` trống**: Fallback an toàn tính giá 1 đêm = `Math.Round(TotalAmount / Math.Max(1, Nights), 0)` cho gói hoàn hủy, hoặc `TotalAmount` cho gói không hoàn hủy (hoặc `DepositAmount` nếu gói không xác định).
- **EC-05 — Khách xuất hiện vào ngày `>= CheckOutDate`**: Không thể khôi phục Booking cũ vì toàn bộ kỳ lưu trú đã kết thúc (`today >= CheckOutDate`); hệ thống báo rõ và hướng dẫn Lễ tân tạo đơn mới.
- **EC-06 — Khôi phục khi phòng cũ đã bị bán cho khách khác**: Khôi phục Booking **không** tự động gán lại số phòng cũ (`RoomAssignmentStatus = Unassigned`); Lễ tân bắt buộc chọn phòng đang trống mới để gán trước khi Check-in.
- **EC-07 — Khôi phục khi Manager duyệt trễ và phòng vừa hết**: Tại thời điểm Manager bấm Duyệt phiếu `NoShowReinstate`, Backend kiểm tra tồn kho lần cuối dưới khóa `Hotel + RoomType`; nếu đã hết phòng thì từ chối duyệt với thông báo lỗi rõ ràng, không tạo overbooking.
- **EC-08 — Đơn đã đánh dấu `NoShow` rồi khách cố thanh toán online**: Cổng thanh toán trực tuyến (`RM-016`) tiếp tục chặn thanh toán cho đơn ở trạng thái `NoShow`.

---

## 3. Requirements *(mandatory)*

### Functional Requirements

- **FR-001 (Cấu hình No-Show theo khách sạn)**: Hệ thống phải lưu trên `Hotel` các thiết lập:
  - `AutoNoShowEnabled` (`bool`, mặc định `true`)
  - `NoShowCutoffTime` (`TimeSpan`, mặc định `23:59:00`)
  - `NoShowCutoffNextDay` (`bool`, mặc định `false` — khi `true` mốc cắt là `CheckInDate.AddDays(1) + NoShowCutoffTime`, khi `false` mốc cắt là `CheckInDate + NoShowCutoffTime`)
  - Mọi phép so sánh mốc cắt phải quy đổi theo `Hotel.TimeZoneId`.
- **FR-002 (UI Cấu hình bên Hotel Manager)**: Trang `/manager/hotel-profile` phải cho phép Hotel Manager xem và cập nhật `AutoNoShowEnabled`, `NoShowCutoffTime`, `NoShowCutoffNextDay` kèm mô tả rõ thời điểm cắt áp dụng (song ngữ VI/EN).
- **FR-003 (Phân quyền Xác nhận No-Show Thủ công cho Lễ tân)**: Bổ sung quyền `BookingHotelPermissions.Bookings.MarkNoShow` (gán mặc định cho `Receptionist`, `HotelManager`, `TenantAdmin`, `SystemAdmin`) và cung cấp API cho Lễ tân:
  - Cho phép bấm xác nhận No-Show thủ công kể từ sau giờ nhận phòng tiêu chuẩn (`StandardCheckInTime`) của ngày `CheckInDate` theo `Hotel.TimeZoneId` (chặn nếu chưa tới `StandardCheckInTime` ngày nhận phòng). Nếu thời điểm thao tác chưa vượt mốc `NoShowCutoffTime`, giao diện hiển thị cảnh báo rõ để Lễ tân xác nhận chắc chắn.
  - Xem trước kết quả xử lý No-Show (`PreviewNoShowAsync`: phí phạt dự kiến theo Rate Plan, hoàn tiền dự kiến, phòng sẽ giải phóng, cờ `IsBeforeCutoff` cảnh báo).
  - Thực thi xác nhận No-Show thủ công (`MarkNoShowAsync`) kèm lý do bắt buộc (tối thiểu 5 ký tự). Receptionist không có quyền `WaivePenalty` (chỉ áp dụng phí chuẩn do Backend tính).
- **FR-004 (Worker Tự động Xử lý No-Show)**: Triển khai `AutoNoShowWorker` (`BackgroundService`) chạy định kỳ (mặc định mỗi 5 phút, cấu hình được) duyệt các khách sạn `Operating` có `AutoNoShowEnabled == true`, tìm các đơn `BookingStatus == Confirmed` chưa Check-in có `hotelNow >= effectiveCutoffDateTime` (trong đó `effectiveCutoffDateTime = max(hotelCutoffDateTime, LateArrivalHoldUntil)` nếu đơn có cờ báo đến muộn), và xử lý từng đơn trong Unit of Work độc lập dưới khóa `IStayInventoryLockProvider`.
- **FR-005 (Giải phóng Phòng An toàn)**: Khi xác nhận No-Show (tự động hoặc thủ công), hệ thống chỉ xử lý khi `BookingStatus == Confirmed && ActualCheckInTime == null`; hủy kích hoạt tất cả `RoomAssignment` đang `IsActive` của đơn, cập nhật `RoomAssignmentStatus = Unassigned` và tính lại `Room.OccupancyStatus` cho từng phòng liên quan.
- **FR-006 (Tính Phí No-Show theo Rate Plan Snapshot)**: Triển khai `NoShowDomainService` tính phí No-Show nhất quán tại Backend dựa trên `Booking.PricingSnapshotJson`:
  - Gói `IsRefundable == false`: `PenaltyAmount = Booking.TotalAmount` (nếu đã trả một phần thì giữ toàn bộ số đã trả, tối đa bằng `TotalAmount`).
  - Gói `IsRefundable == true`: `PenaltyAmount = FirstNightPrice` (từ `DailyPrices[0]` hoặc `TotalAmount / Nights` nếu thiếu snapshot, tối đa bằng `TotalAmount`).
  - Tính `RefundDueAmount = Math.Max(0, TotalPaidAmount - PenaltyAmount)`; nếu `RefundDueAmount > 0` đánh dấu trạng thái chờ hoàn tiền (`PendingRefund`) để Lễ tân/Kế toán hoàn trả đúng quy trình; đồng bộ trạng thái `Folio` (`FolioSyncService`).
- **FR-007 (Thông báo Email & In-App cho Khách hàng)**: Ngay sau khi Booking chuyển sang `NoShow` (tự động hoặc thủ công), gọi `CustomerNotificationPublisher.PublishSafeAsync` với `EventType = BookingMarkedNoShow` (đã có sẵn bridge sang Outbox Email `RM-023` và In-App `RM-022`), đính kèm tham số phí phạt No-Show & hoàn tiền (nếu có), dùng `DeduplicationKey` chống gửi trùng lặp.
- **FR-008 (Lưu Lịch sử Kiểm toán Thống nhất)**: Bổ sung các loại thao tác `StayOperationActionType`: `ManualNoShow`, `AutoNoShow`, `NoShowReinstated`. Mọi thao tác No-Show (tự động, Lễ tân, Manager) và Khôi phục No-Show phải ghi bản ghi `StayOperationAuditLog` chứa: `ActorUserId` (`null` nếu hệ thống), `ActorUserName` (`System` hoặc tên nhân sự), `ActionTime`, `PenaltyAmount`, `RefundAmount`, danh sách phòng giải phóng, lý do và kết quả xử lý.
- **FR-009 (Chặn Check-in đơn `NoShow`)**: Cả Backend (`FrontdeskReservationAppService.CheckInAsync`) và Frontend (`/frontdesk/reservations`, `/frontdesk/check-in-out`) phải chặn tuyệt đối hành động Check-in đối với đơn `BookingStatus == NoShow` và hiển thị thông báo giải thích rõ lý do kèm tùy chọn kiểm tra khôi phục / đặt lại.
- **FR-010 (Quy trình Khôi phục Booking No-Show có Kiểm soát — Reinstate)**:
  - Cung cấp API `PreviewReinstateNoShowAsync(bookingId, hotelId)` kiểm tra điều kiện: đơn đang ở trạng thái `NoShow`, `hotelToday < booking.CheckOutDate.Date`, và kiểm tra tồn kho phòng trống thực tế của `RoomTypeId` cho quãng còn lại (`max(hotelToday, CheckInDate) → CheckOutDate`, đủ `RoomsCount` phòng).
  - Cung cấp API `ReinstateNoShowAsync(bookingId, input)`:
    - Khi khôi phục thành công: **giữ nguyên `CheckInDate`, `CheckOutDate` và `TotalAmount` gốc** (tính đủ kỳ lưu trú gốc vì đêm đầu khách vắng mặt), đặt lại `PenaltyAmount = 0`, `BookingStatus = Confirmed`, `RoomAssignmentStatus = Unassigned`, mở lại `Folio` (`Open`), và ghi `StayOperationAuditLog(NoShowReinstated)`.
    - Nếu người gọi có quyền `Bookings.ApproveException` (Hotel Manager): kiểm tra tồn kho dưới khóa và khôi phục ngay lập tức.
    - Nếu người gọi là Receptionist (chưa có `Bookings.ApproveException`): tạo `OperationalApprovalTicket` loại `NoShowReinstate = 9` gắn `BookingId` gửi tới `/manager/approvals`. Khi Hotel Manager duyệt phiếu, `OperationalApprovalAppService.ApproveAsync` tự động gọi kiểm tra tồn kho lần cuối và thực thi khôi phục Booking.
- **FR-011 (Song ngữ VI/EN & Chuẩn UI)**: 100% nhãn, trạng thái, thông báo lỗi, modal xem trước No-Show / Khôi phục No-Show / Báo đến muộn và loại phiếu duyệt `NoShowReinstate` phải bản địa hóa đầy đủ trong `vi.json`, `en.json`, `fallback-localizations.ts`; dùng `BhDatePipe` (`DD/MM/YYYY` VI, `MM/DD/YYYY` EN) và tuyệt đối không dùng thẻ `<select>` thuần.
- **FR-012 (Ghi nhận Khách báo đến muộn — Late Arrival Hold)**: Cho phép Lễ tân/Manager đánh dấu cờ `IsLateArrivalGuaranteed` kèm mốc giờ giữ phòng `LateArrivalHoldUntil` (theo `Hotel.TimeZoneId`, tối đa đến `CheckOutDate`) và ghi chú cho đơn `Confirmed`. Khi cờ đang hiệu lực (`hotelNow < LateArrivalHoldUntil`), `AutoNoShowWorker` bỏ qua không tự hủy phòng của đơn đó; nếu quá `LateArrivalHoldUntil` mà khách vẫn chưa Check-in thì Worker tự động chuyển `NoShow` bình thường.

### Key Entities *(conceptual)*

- **`Hotel` (mở rộng)**: Thêm `AutoNoShowEnabled`, `NoShowCutoffTime`, `NoShowCutoffNextDay`.
- **`Booking` (mở rộng kiểm soát)**: Tận dụng `BookingStatus = NoShow`, `PenaltyAmount`, `WaivePenaltyReason`, bổ sung thông tin ghi nhận thời điểm No-Show (`NoShowProcessedAt`, `NoShowReason`, `IsAutoNoShow`) và cờ/thời điểm khôi phục nếu cần đối soát.
- **`StayOperationAuditLog` (mở rộng enum)**: Thêm `ManualNoShow`, `AutoNoShow`, `NoShowReinstated` lưu đủ tác nhân, thời điểm, phí phạt, phòng giải phóng và kết quả.
- **`OperationalApprovalTicket` (mở rộng enum)**: Thêm `ApprovalTicketType.NoShowReinstate = 9` cho quy trình Lễ tân xin duyệt khôi phục đơn No-Show.

---

## 4. Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% đơn `Confirmed` chưa Check-in quá giờ No-show Cut-off tại các khách sạn bật `AutoNoShowEnabled` được hệ thống tự động chuyển `NoShow` và giải phóng toàn bộ `RoomAssignment` trong vòng tối đa **1 chu kỳ quét (≤ 5 phút)** sau giờ cắt.
- **SC-002**: 0% trường hợp giải phóng nhầm phòng của đơn đã `CheckedIn` (kể cả khi Check-in và Auto No-Show xảy ra đồng thời nhờ khóa theo `BookingId`).
- **SC-003**: 100% phí phạt No-Show (tự động và thủ công bởi Lễ tân) khớp chính xác với chính sách Rate Plan chụp tại thời điểm đặt phòng (`IsRefundable` + `DailyPrices[0]` / `TotalAmount`), được kiểm chứng bằng Domain Unit Tests.
- **SC-004**: 100% đơn chuyển sang `NoShow` sinh đúng 1 bản ghi `StayOperationAuditLog` đầy đủ thông tin và phát đúng 1 thông báo Email + In-App `BookingMarkedNoShow` (không trùng lặp).
- **SC-005**: 100% nỗ lực Check-in trực tiếp trên đơn `NoShow` bị chặn tại Backend; luồng Khôi phục Booking (`Reinstate`) kiểm tra tồn kho thực tế cho quãng lưu trú còn lại và đảm bảo 0% overbooking khi phòng đã bán cho khách khác.
- **SC-006**: Backend build `0 Errors`, `BookingHotel.Domain.Tests` đạt **100% PASS** (bao gồm bộ unit test mới cho `NoShowDomainService`), Angular `ngc --noEmit` đạt **0 Errors**.

---

## 5. Clarifications (Resolved — 2026-12-09)

- **Q1 — Khôi phục (Reinstate) đơn No-Show ngày hôm sau**: **Giữ nguyên `CheckInDate`, `CheckOutDate` và `TotalAmount` gốc** (tính đủ kỳ lưu trú gốc vì đêm đầu khách bỏ lỡ), đồng thời đặt lại `PenaltyAmount = 0`, `RoomAssignmentStatus = Unassigned` và mở lại `Folio` (`Open`).
- **Q2 — Thời điểm Lễ tân được bấm Xác nhận No-Show thủ công**: **Cho phép sau giờ nhận phòng tiêu chuẩn (`StandardCheckInTime`)** của ngày nhận phòng theo `Hotel.TimeZoneId`, kèm cảnh báo rõ trên UI nếu thời điểm thao tác chưa vượt mốc `NoShowCutoffTime`.
- **Q3 — Cờ bảo vệ đơn báo đến muộn (Late Arrival Hold)**: **Có** — Lễ tân có thể ghi nhận khách báo đến muộn kèm mốc giờ giữ phòng `LateArrivalHoldUntil` để tạm hoãn `AutoNoShowWorker` qua giờ cắt mặc định.
