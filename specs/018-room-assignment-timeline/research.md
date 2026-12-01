# Research & Architectural Decisions: RM-018 — Room Assignment Timeline & Multi-Room Assignment

**Feature**: `018-room-assignment-timeline` | **Date**: 2026-11-30  
**Spec**: [spec.md](./spec.md)

---

## R1. Biểu diễn `PlannedCheckInDateTime` & `PlannedCheckOutDateTime` trên `RoomAssignment`

- **Decision**: Lưu `PlannedCheckInDateTime` và `PlannedCheckOutDateTime` (kiểu `DateTime` theo giờ địa phương khách sạn, nhất quán với `FromDate`, `ToDate`, `Booking.CheckInDate`, `Booking.CheckOutDate` và `Hotel.StandardCheckInTime`/`StandardCheckOutTime`). Công thức mặc định khi khởi tạo:
  - `PlannedCheckInDateTime = FromDate.Date.Add(hotel.StandardCheckInTime)` (fallback `14:00:00`)
  - `PlannedCheckOutDateTime = ToDate.Date.Add(hotel.StandardCheckOutTime)` (fallback `12:00:00`)
  - EF Core migration chạy SQL backfill chuẩn hóa toàn bộ dòng `AppRoomAssignments` cũ kết nối sang `AppHotels` để bảo đảm tương thích ngược 100% (`EC-01`).
- **Rationale**: Toàn bộ cột ngày lưu trú (`Booking.CheckInDate`, `Booking.CheckOutDate`, `RoomAssignment.FromDate`, `RoomAssignment.ToDate`) trong hệ thống hiện tại đang lưu theo giờ/ngày địa phương của khách sạn (hotel-local wall clock), còn thời điểm thao tác hệ thống (`ActualCheckInTime`, `ActualCheckOutTime`, `CreationTime`) dùng `Clock.Now`. Lưu `PlannedCheckInDateTime` / `PlannedCheckOutDateTime` theo wall-clock của khách sạn loại bỏ hoàn toàn lỗi lệch múi giờ DST hoặc lệch ngày khi hiển thị Gantt Timeline theo cột ngày `dd/MM`, đồng thời cho phép `RM-019` (Early Check-in) và `RM-020` (Early/Late Check-out) cộng/trừ trực tiếp số phút từ `StandardCheckInTime`/`StandardCheckOutTime`.
- **Alternatives considered**:
  - *Lưu `DateTimeOffset` UTC rồi quy đổi mỗi lần truy vấn*: Tăng độ phức tạp truy vấn EF Core/SQL Server, dễ lệch biên ngày khi đối chiếu với `FromDate`/`ToDate` hiện hành vốn là `DateTime` không múi giờ.

---

## R2. Công thức Kiểm tra Trùng lặp Khung giờ & Khoảng đệm Chuyển giao (Turnover Buffer)

- **Decision**: Áp dụng hàm thuần túy trên `FrontdeskStayDomainService`:
  - Hai khoảng thời gian `[startA, endA)` và `[startB, endB)` trên **cùng một phòng vật lý** (với `IsActive == true` và thuộc hai Booking khác nhau) được xem là **xung đột** khi và chỉ khi:
    ```csharp
    startA < endB.AddMinutes(turnoverBufferMinutes) && startB < endA.AddMinutes(turnoverBufferMinutes)
    ```
  - Khoảng trống chuyển giao giữa Booking trước (`prev`) và Booking sau (`next`) trên cùng phòng:
    ```csharp
    gapMinutes = (int)Math.Floor((next.PlannedCheckInDateTime - prev.PlannedCheckOutDateTime).TotalMinutes)
    ```
    - `gapMinutes < 0`: **Trùng lặp trực tiếp (DirectOverlap)** — chặn tuyệt đối.
    - `0 <= gapMinutes < turnoverBufferMinutes`: **Thiếu khoảng đệm chuyển giao (InsufficientBuffer)** — chặn khi gán/đổi phòng và hiển thị cảnh báo đỏ trên Timeline.
    - `gapMinutes >= turnoverBufferMinutes`: **Hợp lệ (Valid)** — cho phép nối tiếp cùng ngày (ví dụ `12:00 → 14:00` = `120 phút >= 60 phút`).
  - Đối với **`RoomClosure`** (`Pending` hoặc `Active`): chuẩn hóa khoảng đóng phòng thành `[closure.StartDate.Date, (closure.EndDate?.Date.AddDays(1) ?? DateTime.MaxValue))` (tính hết ngày `EndDate` nếu đóng theo ngày, hoặc đối chiếu `FromDate < End && ToDate > Start` khi `EndDate` đóng theo mốc cuối ngày) nhất quán với `HasOverlapWithClosures` hiện tại, đồng thời kiểm tra cả ở mức `PlannedCheckInDateTime`/`PlannedCheckOutDateTime`.
- **Rationale**: Một công thức đối xứng duy nhất xử lý gọn cả hai chiều (Booking mới đến trước hoặc đến sau Booking hiện hữu), chính xác ở biên `gapMinutes == turnoverBufferMinutes` (cho phép), dễ viết unit test bao phủ 100% và tái sử dụng trực tiếp cho `RM-019` và `RM-020`.
- **Alternatives considered**:
  - *Chỉ kiểm tra trùng ngày rồi viết riêng logic đặc biệt cho cùng ngày*: Dễ sót trường hợp Late Check-out lấn sang ngày hôm sau hoặc buffer lớn hơn khoảng cách tiêu chuẩn (`EC-02`).

---

## R3. Cơ chế Khóa Đồng thời (Concurrency Control) Chống Tranh chấp Phòng

- **Decision**: Tái sử dụng `IStayInventoryLockProvider.AcquireRoomTypeAndBookingLockAsync(hotelId, roomTypeId, bookingId)` hiện có trong `BookingHotel.Application/Concurrency/StayInventoryLockProvider.cs` cho toàn bộ thao tác ghi phân bổ phòng: `AssignRoomAsync`, `AssignRoomsAsync`, `ReassignRoomAsync`, `CheckInAsync`, `CreateDirectBookingAsync` (và giữ nguyên trong `ExtendStayAsync`, `CustomerBookingAppService`).
- **Rationale**: Vì mọi phòng vật lý được gán cho một Booking đều thuộc cùng một `RoomTypeId` (`BR-004`), khóa theo thứ tự xác định `(HotelId, RoomTypeId) -> BookingId` đảm bảo **mọi thao tác gán/đổi phòng trên cùng hạng phòng của khách sạn được tuần tự hóa tuyệt đối**, loại bỏ 100% cả race condition hai lễ tân cùng gán 1 phòng cho 2 đơn khác nhau (`EC-09`) lẫn deadlock khi hai thao tác liên quan đến nhiều phòng cùng hạng.
- **Alternatives considered**:
  - *Tạo thêm lock theo từng `RoomId`*: Khi gán nhiều phòng `[R1, R2]` hoặc swap `R1 -> R2` kết hợp `ExtendStay` vốn khóa theo `RoomType -> Booking`, thêm lock tầng `RoomId` làm phức tạp thứ tự khóa mà không cần thiết vì một khách sạn thường có lưu lượng lễ tân đồng thời trên cùng 1 hạng phòng rất thấp (thời gian giữ lock < 50ms).

---

## R4. Hợp đồng API Đa phòng & Khả năng Tương thích Ngược

- **Decision**:
  - Giữ nguyên endpoint cũ `POST /api/app/frontdesk/reservations/{id}/assign-room` (ủy quyền nội bộ sang logic mới cho đơn 1 phòng hoặc thêm phòng khi chưa đủ `RoomsCount` để không phá vỡ bất kỳ caller hiện có nào).
  - Bổ sung 2 endpoint chuyên biệt, ngữ nghĩa rõ ràng:
    1. `POST /api/app/frontdesk/reservations/{id}/assign-rooms`: Nhận `List<Guid> RoomIds` (`0..RoomsCount`), dành cho đơn **chưa Check-in** (`PendingConfirmation`, `PendingPayment`, `Confirmed`) — cho phép gán từng phần (`PartiallyAssigned`), gỡ bớt hoặc thay danh sách phòng trong 1 transaction nguyên tử; chặn nếu `CheckedIn`.
    2. `POST /api/app/frontdesk/reservations/{id}/reassign-room`: Nhận `FromRoomId`, `ToRoomId`, `Reason?` — thực hiện **đổi phòng 1-đổi-1** nguyên tử cho cả đơn chưa Check-in lẫn đơn **`CheckedIn`** (luôn bảo toàn đúng số lượng phòng đang gán, không làm mất các phòng còn lại, bắt buộc phòng đích `Ready/Clean` nếu đang `CheckedIn`).
  - Nâng cấp `FrontdeskCheckInDto`: Bổ sung `List<Guid>? RoomIds` bên cạnh `Guid? RoomId` (nếu `RoomIds` có giá trị thì dùng `RoomIds`, ngược lại dùng `[RoomId]`, hoặc nếu cả hai trống nhưng Booking đã `Assigned` đủ `RoomsCount` phòng thì dùng chính danh sách phòng đang gán); bắt buộc đủ đúng `Booking.RoomsCount` phòng sạch/sẵn sàng trước khi Check-in.
- **Rationale**: Tách `assign-rooms` (linh hoạt `0..N` trước Check-in) khỏi `reassign-room` (bất biến 1-đổi-1 cho đơn `CheckedIn` và điều phối xung đột Timeline) khớp 100% với kết quả Clarify Q1, dễ kiểm thử và ngăn triệt để lỗi vô tình làm rơi đơn `CheckedIn` về `PartiallyAssigned`.
- **Alternatives considered**:
  - *Gộp chung một API `assign-rooms` cho mọi trạng thái*: Dễ gây hiểu nhầm ở UI khi đổi 1 phòng của khách đang ở nhiều phòng và tăng nguy cơ client gửi thiếu phòng làm mất phân bổ các phòng còn lại.

---

## R5. Điều kiện Lọc Phòng Khả dụng (Gán trước vs Check-in)

- **Decision**: Nâng cấp `GET /api/app/frontdesk/reservations/{id}/available-rooms` bổ sung tham số tùy chọn `bool? forCheckIn` (và trả kèm thông tin `HousekeepingStatus`, `OccupancyStatus`, `IsReadyForImmediateCheckIn` trên `FrontdeskAvailableRoomDto`):
  - **Chế độ Check-in ngay / Đổi phòng khi đang `CheckedIn`** (`forCheckIn == true || booking.BookingStatus == BookingStatus.CheckedIn`): Yêu cầu `IsActive`, `OperationalStatus == Active`, `OccupancyStatus != Blocked && != Occupied`, `HousekeepingStatus != Dirty && != Cleaning`, và không trùng lịch phân bổ (khung ngày-giờ + buffer) / `RoomClosure`.
  - **Chế độ Gán trước cho đơn chưa Check-in** (`forCheckIn != true && booking.BookingStatus != BookingStatus.CheckedIn`): Yêu cầu `IsActive`, `OperationalStatus == Active`, `OccupancyStatus != Blocked`, và không trùng lịch phân bổ (khung ngày-giờ + buffer) / `RoomClosure` trong khoảng `[PlannedCheckInDateTime, PlannedCheckOutDateTime)`. Nếu ngày nhận phòng là hôm nay (`CheckInDate.Date <= hotelToday`) vẫn đánh dấu cờ `IsReadyForImmediateCheckIn` để Lễ tân thấy phòng nào đang sạch sẵn sàng ngay.
- **Rationale**: Giải quyết triệt để `EC-05` & `FR-015`: một Booking nhận phòng tuần sau hoàn toàn có thể được gán trước vào phòng 201 đang có khách khác ở hôm nay (sẽ check-out trước ngày nhận của Booking đó) hoặc phòng vừa check-out đang chờ dọn!
- **Alternatives considered**:
  - *Luôn lọc bỏ phòng đang `Occupied` hoặc `Dirty`*: Làm Lễ tân không thể gán trước phòng cho các Booking nối tiếp cùng ngày hoặc Booking tương lai, đi ngược mục tiêu cốt lõi của Timeline.

---

## R6. Kiến trúc Frontend Dùng chung Cho Frontdesk & Manager Portal

- **Decision**:
  - Tạo feature module dùng chung `RoomTimelineComponent` (standalone component) tại `angular/src/app/admin/frontdesk/room-timeline/` (kèm các modal dùng chung `MultiRoomAssignModalComponent` và `TimeConflictCheckModalComponent`) nhận `@Input() portalMode: 'frontdesk' | 'manager'` (hoặc đọc từ `route.data['portalMode']`).
  - Đăng ký hai route:
    - `/frontdesk/room-timeline` trong `FRONTDESK_ROUTES` (`data: { portalMode: 'frontdesk' }`) + menu item trong `ReceptionistLayoutComponent` + nút chuyển nhanh `"Dòng thời gian"` ↔ `"Lưới phòng"` trên header của cả `RoomRackComponent` và `RoomTimelineComponent`.
    - `/manager/room-timeline` trong `MANAGER_ROUTES` (`data: { portalMode: 'manager' }`) + menu item trong `HotelManagerLayoutComponent`, tự động phản ứng với `PropertyContextService.currentHotelId()`.
  - Styling tuân thủ tuyệt đối Hiến pháp VII:
    - Khi `portalMode === 'frontdesk'`: áp dụng theme Lễ tân (`#99FF99` hành động chính/sẵn sàng, `#808080` phụ trợ/viền).
    - Khi `portalMode === 'manager'`: áp dụng theme Quản lý (nền trắng `#FFFFFF`, điểm nhấn Cyan `#00FFFF` / dark slate `#0f172a` tương phản cao, hiển thị nút cấu hình `TurnoverBufferMinutes` trực tiếp trên toolbar).
  - Toàn bộ bộ lọc dropdown sử dụng `<bh-searchable-select>` (không dùng `<select>` gốc của trình duyệt).
- **Rationale**: Đáp ứng 100% Clarify Q2 mà không nhân đôi code UI/logic phức tạp của Gantt Timeline, đồng thời giữ ranh giới màu sắc và phân quyền rõ ràng giữa 2 portal.
- **Alternatives considered**:
  - *Viết 2 component riêng cho Frontdesk và Manager*: Gấp đôi chi phí bảo trì và dễ lệch hành vi khi mở rộng sang `RM-019`/`RM-020`.

---

## R7. Chiến lược Dựng Giao diện Gantt Timeline (Pure CSS Grid + Angular Signals)

- **Decision**: Xây dựng Gantt Timeline thuần bằng **CSS Grid + Angular Signals + `ChangeDetectionStrategy.OnPush`** (không cài thêm thư viện Gantt bên thứ ba nặng nề):
  - Trục ngang chia theo cột ngày (`7`, `14` hoặc `30` ngày); vị trí trái (`left%`) và độ rộng (`width%`) của mỗi thanh Booking được tính chính xác đến từng phút trong cửa sổ `[windowStart, windowEnd]` dựa trên `PlannedCheckInDateTime` và `PlannedCheckOutDateTime`.
  - Nhờ định vị theo tỷ lệ phần trăm chính xác theo giờ, hai Booking nối tiếp cùng ngày (`12:00` kết thúc và `14:00` bắt đầu) **tự nhiên nằm nối tiếp ngay trên cùng một hàng** với khoảng hở trực quan đúng tại vị trí giữa ngày chuyển giao — nơi gắn huy hiệu chỉ báo khoảng đệm (`120p` màu xanh hoặc `30p ⚠` màu đỏ)!
  - Thanh Booking bị cắt ở rìa trái/phải cửa sổ (`EC-08`) hiển thị bo góc phẳng + mũi tên chỉ hướng tiếp nối, tooltip hiển thị đầy đủ khung giờ gốc.
- **Rationale**: Nhẹ, tốc độ render < 50ms cho 100 phòng × 30 ngày (`SC-001`), kiểm soát tuyệt đối màu sắc chuẩn Hiến pháp và tránh xung đột CSS/dependency với Angular 21 + ABP 10.7.
- **Alternatives considered**:
  - *Cài đặt thư viện thương mại (Bryntum / DHTMLX / FullCalendar Resource Timeline)*: Yêu cầu bản quyền trả phí cho resource timeline và khó tùy biến theo chuẩn Hiến pháp & i18n ABP.

---

## R8. Quyền & Nhật ký Kiểm toán (Permissions & Audit Logging)

- **Decision**:
  - Tái sử dụng quyền sẵn có (không cần phá vỡ cấu trúc phân quyền Wave 0):
    - Xem Timeline & Mô phỏng xung đột khung giờ: `[Authorize(BookingHotelPermissions.Bookings.Default)]` + `CheckFrontdeskHotelAccessAsync(hotelId)` (cho phép Receptionist, HotelManager, TenantAdmin trong phạm vi `UserHotelAssignment`).
    - Gán đa phòng (`AssignRooms`) & Đổi phòng (`ReassignRoom`): `[Authorize(BookingHotelPermissions.Bookings.Default)]` + `CheckFrontdeskHotelAccessAsync(hotelId)` (đồng nhất với `AssignRoomAsync` hiện hành).
    - Cập nhật `TurnoverBufferMinutes`: `[Authorize(BookingHotelPermissions.Hotels.Default)]` + `CheckFrontdeskHotelAccessAsync(hotelId)` (chỉ HotelManager & TenantAdmin được phép; Receptionist bị chặn 403).
  - Mở rộng `StayOperationAuditActionType` bổ sung:
    - `AssignRooms = 5` (ghi nhận khi gán/cập nhật danh sách đa phòng)
    - `ReassignRoom = 6` (ghi nhận khi đổi phòng 1-đổi-1 / điều phối xung đột, kèm `BeforeValueJson` phòng cũ, `AfterValueJson` phòng mới, và `Reason`).
  - Thay đổi `Hotel.TurnoverBufferMinutes` được ABP tự động ghi nhận qua `FullAuditedAggregateRoot` (`LastModificationTime`, `LastModifierId`) trên `AppHotels`.
- **Rationale**: Giữ `AppStayOperationAuditLogs.BookingId` (FK bắt buộc tới `AppBookings`) hoàn toàn sạch sẽ, không phải nới lỏng ràng buộc khóa ngoại hiện có.
