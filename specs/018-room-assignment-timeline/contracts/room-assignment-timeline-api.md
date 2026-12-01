# API & UI Contracts: RM-018 — Room Assignment Timeline & Multi-Room Assignment

**Feature**: `018-room-assignment-timeline` | **Date**: 2026-11-30  
**Spec**: [spec.md](./spec.md)

---

## 1. Backend REST API Contracts

### 1.1. Timeline Controller (`api/app/frontdesk/room-timeline`)

Controller: `FrontdeskRoomTimelineController : BookingHotelController, IFrontdeskRoomTimelineAppService`  
Application Service: `FrontdeskRoomTimelineAppService : FrontdeskAppServiceBase, IFrontdeskRoomTimelineAppService`

#### A. Lấy dữ liệu Lịch phân bổ phòng dòng thời gian
- **Endpoint**: `GET /api/app/frontdesk/room-timeline`
- **Authorization**: `[Authorize(BookingHotelPermissions.Bookings.Default)]` + `CheckFrontdeskHotelAccessAsync(input.HotelId)` (cho phép Receptionist, HotelManager, TenantAdmin trong phạm vi `UserHotelAssignment`)
- **Query Input (`GetRoomTimelineInputDto`)**:
  - `HotelId` (`Guid`, `[Required]`)
  - `FromDate` (`DateTime`, `[Required]` — lấy phần `.Date` theo múi giờ khách sạn)
  - `ToDate` (`DateTime`, `[Required]` — `ToDate >= FromDate`, `(ToDate - FromDate).Days <= 31`)
  - `RoomTypeId` (`Guid?`)
  - `Floor` (`int?`)
  - `Keyword` (`string?`, `[StringLength(128)]` — lọc theo mã Booking, tên khách, SĐT hoặc số phòng)
  - `IncludeCompleted` (`bool?` — mặc định `true` nếu `FromDate.Date < hotelToday`, ngược lại `false`)
  - `IncludePendingUnassigned` (`bool` — mặc định `false`: danh sách đơn chờ gán chỉ lấy `Confirmed`; nếu `true` gộp thêm `PendingConfirmation` và `PendingPayment`)
- **Response (`RoomTimelineDto`)**:
  ```json
  {
    "hotelId": "guid",
    "hotelName": "string",
    "timeZoneId": "Asia/Ho_Chi_Minh",
    "standardCheckInTime": "14:00:00",
    "standardCheckOutTime": "12:00:00",
    "turnoverBufferMinutes": 60,
    "canEditTurnoverBuffer": true,
    "fromDate": "2026-12-01T00:00:00",
    "toDate": "2026-12-14T00:00:00",
    "hotelToday": "2026-12-01T00:00:00",
    "roomTypes": [{ "id": "guid", "name": "Phòng đôi Superior" }],
    "floors": [1, 2, 3],
    "summary": {
      "totalRooms": 20,
      "activeBookingsInRange": 14,
      "unassignedBookingsCount": 2,
      "partiallyAssignedBookingsCount": 1,
      "bufferWarningCount": 1,
      "closureCount": 1
    },
    "rooms": [
      {
        "roomId": "guid",
        "roomNumber": "201",
        "floor": 2,
        "building": "A",
        "roomTypeId": "guid",
        "roomTypeName": "Phòng đôi Superior",
        "rackStatus": 1,
        "occupancyStatus": 1,
        "operationalStatus": 1,
        "housekeepingStatus": 1,
        "assignments": [
          {
            "assignmentId": "guid",
            "bookingId": "guid",
            "bookingCode": "BH-20261201-ABC123",
            "guestFullName": "Nguyễn Văn A",
            "guestPhone": "0901234567",
            "bookingStatus": 3,
            "paymentStatus": 3,
            "roomAssignmentStatus": 2,
            "roomsCount": 2,
            "assignedRoomsCount": 2,
            "assignedRoomNumbers": ["201", "202"],
            "fromDate": "2026-12-01T00:00:00",
            "toDate": "2026-12-03T00:00:00",
            "plannedCheckInDateTime": "2026-12-01T14:00:00",
            "plannedCheckOutDateTime": "2026-12-03T12:00:00",
            "isActive": true,
            "isHistoricalCompleted": false,
            "hasClosureConflict": false,
            "totalAmount": 1800000,
            "outstandingAmount": 0
          }
        ],
        "closures": [
          {
            "closureId": "guid",
            "closureType": 1,
            "status": 2,
            "reason": "Bảo trì điều hòa",
            "startDate": "2026-12-06T00:00:00",
            "endDate": "2026-12-07T00:00:00"
          }
        ],
        "turnoverGaps": [
          {
            "previousBookingId": "guid",
            "previousBookingCode": "BH-20261201-ABC123",
            "previousCheckOutDateTime": "2026-12-03T12:00:00",
            "nextBookingId": "guid",
            "nextBookingCode": "BH-20261203-XYZ789",
            "nextCheckInDateTime": "2026-12-03T14:00:00",
            "gapMinutes": 120,
            "requiredBufferMinutes": 60,
            "status": 1
          }
        ]
      }
    ],
    "unassignedBookings": [
      {
        "bookingId": "guid",
        "bookingCode": "BH-20261204-NEW001",
        "guestFullName": "Trần Thị B",
        "guestPhone": "0912345678",
        "roomTypeId": "guid",
        "roomTypeName": "Phòng đôi Superior",
        "roomsCount": 2,
        "assignedRoomsCount": 1,
        "assignedRoomIds": ["guid"],
        "assignedRoomNumbers": ["205"],
        "checkInDate": "2026-12-04T00:00:00",
        "checkOutDate": "2026-12-06T00:00:00",
        "plannedCheckInDateTime": "2026-12-04T14:00:00",
        "plannedCheckOutDateTime": "2026-12-06T12:00:00",
        "bookingStatus": 2,
        "roomAssignmentStatus": 3
      }
    ]
  }
  ```

#### B. Kiểm tra mô phỏng xung đột khung giờ & Booking kế tiếp (US4 / FR-013)
- **Endpoint**: `POST /api/app/frontdesk/room-timeline/check-time-conflict`
- **Authorization**: `[Authorize(BookingHotelPermissions.Bookings.Default)]` + `CheckFrontdeskHotelAccessAsync(input.HotelId)`
- **Note**: **Chỉ đọc / mô phỏng** — tuyệt đối không thay đổi dữ liệu DB.
- **Request (`CheckTimelineTimeConflictInputDto`)**:
  - `HotelId` (`Guid`, `[Required]`)
  - `BookingId` (`Guid`, `[Required]`)
  - `RoomId` (`Guid?` — nếu null sẽ kiểm tra toàn bộ các phòng đang gán của Booking)
  - `ProposedCheckInDateTime` (`DateTime?` — nếu null giữ nguyên `PlannedCheckInDateTime` hiện tại)
  - `ProposedCheckOutDateTime` (`DateTime?` — nếu null giữ nguyên `PlannedCheckOutDateTime` hiện tại)
- **Response (`CheckTimelineTimeConflictResultDto`)**:
  - `CanAccommodate` (`bool`)
  - `TurnoverBufferMinutes` (`int`)
  - `CurrentCheckInDateTime` (`DateTime`)
  - `CurrentCheckOutDateTime` (`DateTime`)
  - `ProposedCheckInDateTime` (`DateTime`)
  - `ProposedCheckOutDateTime` (`DateTime`)
  - `BookingConflicts` (`List<TimelineBookingConflictItemDto>`):
    - `RoomId`, `RoomNumber`
    - `ConflictingBookingId`, `ConflictingBookingCode`, `ConflictingGuestName`, `ConflictingGuestPhone`
    - `ConflictingBookingStatus`
    - `ConflictingCheckInDateTime`, `ConflictingCheckOutDateTime`
    - `Direction` (`"Next"` | `"Previous"` | `"Overlap"`)
    - `GapMinutes` (`int`), `ShortfallMinutes` (`int`), `TurnoverStatus` (`TimelineTurnoverStatus`)
    - `CanReassignConflictingBooking` (`bool`)
    - `SuggestedAlternativeRooms` (`List<FrontdeskAvailableRoomDto>` — các phòng trống cùng hạng phòng có thể chuyển Booking xung đột sang)
  - `ClosureConflicts` (`List<TimelineClosureConflictItemDto>`):
    - `RoomId`, `RoomNumber`, `ClosureId`, `Reason`, `StartDate`, `EndDate`

#### C. Cập nhật Thời gian đệm chuyển giao (`TurnoverBufferMinutes`)
- **Endpoint**: `PUT /api/app/frontdesk/room-timeline/turnover-buffer`
- **Authorization**: `[Authorize(BookingHotelPermissions.Hotels.Default)]` + `CheckFrontdeskHotelAccessAsync(input.HotelId)` (chỉ HotelManager / TenantAdmin; Receptionist nhận `403 Forbidden`)
- **Request (`UpdateHotelTurnoverBufferDto`)**:
  - `HotelId` (`Guid`, `[Required]`)
  - `TurnoverBufferMinutes` (`int`, `[Range(0, 240)]`)
  - `ConfirmExceedStandardGap` (`bool` — bắt buộc `true` nếu `TurnoverBufferMinutes > standardGapMinutes`, nếu không trả `BusinessException("BookingHotel:TurnoverBufferExceedsStandardGapConfirmationRequired")`)
- **Response (`HotelTurnoverBufferResultDto`)**:
  - `HotelId`, `TurnoverBufferMinutes`, `StandardCheckInTime`, `StandardCheckOutTime`, `StandardGapMinutes`, `ExceedsStandardGap`

---

### 1.2. Nâng cấp Frontdesk Reservation Controller (`api/app/frontdesk/reservations`)

#### A. Danh sách phòng khả dụng (nâng cấp `GET /{id}/available-rooms`)
- **Endpoint**: `GET /api/app/frontdesk/reservations/{id}/available-rooms?hotelId={hotelId}&forCheckIn={bool?}&excludeRoomId={guid?}`
- **Response**: `List<FrontdeskAvailableRoomDto>` — bổ sung các trường:
  - `OccupancyStatus` (`RoomOccupancyStatus`)
  - `HousekeepingStatus` (`HousekeepingStatus`)
  - `IsReadyForImmediateCheckIn` (`bool`)
  - `IsCurrentlyAssignedToThisBooking` (`bool`)

#### B. Gán đa phòng cho Booking chưa Check-in (`POST /{id}/assign-rooms`)
- **Endpoint**: `POST /api/app/frontdesk/reservations/{id}/assign-rooms`
- **Authorization**: `[Authorize(BookingHotelPermissions.Bookings.Default)]` + `CheckFrontdeskHotelAccessAsync(input.HotelId)`
- **Request (`AssignFrontdeskRoomsDto`)**:
  - `HotelId` (`Guid`, `[Required]`)
  - `RoomIds` (`List<Guid>`, `[Required]` — độ dài `0..Booking.RoomsCount`, không chứa ID trùng lặp)
  - `Reason` (`string?`, `[StringLength(500)]`)
- **Business Validation**:
  - Chặn nếu `BookingStatus == CheckedIn` → `BookingHotel:CheckedInBookingMustUseReassign`
  - Chặn nếu `BookingStatus` thuộc `Completed`, `Cancelled`, `Rejected`, `NoShow` → `BookingHotel:FrontdeskInvalidBookingTransition`
  - Chặn nếu `RoomIds.Distinct().Count() != RoomIds.Count` → `BookingHotel:DuplicateRoomAssignmentRequested`
  - Chặn nếu `RoomIds.Count > Booking.RoomsCount` → `BookingHotel:AssignedRoomsExceedBookingCount`
  - Kiểm tra khung ngày-giờ + `TurnoverBufferMinutes` + `RoomClosure` cho từng phòng mới dưới khóa `AcquireRoomTypeAndBookingLockAsync`.
  - Ghi `StayOperationAuditLog` (`AssignRooms = 5`).
- **Response**: `FrontdeskReservationDetailDto` (bổ sung `AssignedRoomIds: List<Guid>`, `AssignedRooms: List<FrontdeskAssignedRoomItemDto>`, `PlannedCheckInDateTime`, `PlannedCheckOutDateTime`).

#### C. Đổi phòng 1-đổi-1 nguyên tử (`POST /{id}/reassign-room`)
- **Endpoint**: `POST /api/app/frontdesk/reservations/{id}/reassign-room`
- **Authorization**: `[Authorize(BookingHotelPermissions.Bookings.Default)]` + `CheckFrontdeskHotelAccessAsync(input.HotelId)`
- **Request (`ReassignFrontdeskRoomDto`)**:
  - `HotelId` (`Guid`, `[Required]`)
  - `FromRoomId` (`Guid`, `[Required]` — phải là 1 phòng hiện đang gán cho Booking)
  - `ToRoomId` (`Guid`, `[Required]` — khác `FromRoomId`, chưa thuộc Booking này, cùng hạng phòng)
  - `Reason` (`string?`, `[StringLength(500)]`)
- **Business Validation**:
  - Cho phép với `PendingConfirmation`, `PendingPayment`, `Confirmed`, `CheckedIn`.
  - Nếu `CheckedIn`: `ToRoomId` bắt buộc sạch/sẵn sàng (`Ready`), không `Occupied`/`Dirty`/`Cleaning`/`Blocked`.
  - Chỉ tắt `IsActive = false` cho đúng `FromRoomId` và tạo phân bổ mới cho `ToRoomId`, bảo toàn 100% các phòng còn lại của Booking.
  - Tính lại `OccupancyStatus` của `FromRoomId` và đặt `OccupancyStatus` của `ToRoomId` (`Occupied` nếu `CheckedIn`, ngược lại `Reserved` nếu đang `Vacant`).
  - Ghi `StayOperationAuditLog` (`ReassignRoom = 6`).
- **Response**: `FrontdeskReservationDetailDto`.

#### D. Nâng cấp Check-in đa phòng (`POST /{id}/check-in`)
- **Endpoint**: `POST /api/app/frontdesk/reservations/{id}/check-in`
- **Request (`FrontdeskCheckInDto`)**:
  - Giữ `Guid? RoomId` (tương thích ngược cho đơn 1 phòng) và bổ sung `List<Guid>? RoomIds` (dùng cho đơn `RoomsCount >= 1`).
  - Nếu `RoomIds` được truyền: bắt buộc `RoomIds.Count == Booking.RoomsCount`, không trùng lặp, tất cả sạch/sẵn sàng và không xung đột lịch/buffer/`RoomClosure`.
  - Nếu cả `RoomIds` và `RoomId` không truyền: sử dụng các phòng đang được gán (`IsActive`) của Booking nếu đã đủ `RoomsCount`.
  - Thực hiện dưới khóa `AcquireRoomTypeAndBookingLockAsync`: cập nhật phân bổ, chuyển `BookingStatus = CheckedIn`, `ActualCheckInTime = Clock.Now`, và chuyển **tất cả `N` phòng** sang `RoomOccupancyStatus.Occupied`.

#### E. Đồng bộ `ManagerHotelProfileDto` (`GET/PUT /api/app/manager/hotel-profile`)
- Thêm `TurnoverBufferMinutes` (`int`, `[Range(0, 240)]`) vào `ManagerHotelProfileDto` và `UpdateManagerHotelProfileDto` để trang Hồ sơ khách sạn (`/manager/hotel-profile`) luôn hiển thị và đồng bộ 2 chiều với thanh công cụ Timeline.

---

## 2. Danh mục Mã Lỗi Nghiệp Vụ Mới (Localization Keys `vi.json` & `en.json`)

| Error Code | Ý nghĩa |
| --- | --- |
| `BookingHotel:DuplicateRoomAssignmentRequested` | Danh sách phòng chọn chứa phòng bị trùng lặp. |
| `BookingHotel:AssignedRoomsExceedBookingCount` | Số lượng phòng chọn vượt quá số phòng đã đặt (`RoomsCount`). |
| `BookingHotel:CheckedInBookingMustUseReassign` | Đơn đang lưu trú không được gỡ bớt phòng; chỉ hỗ trợ đổi phòng 1-đổi-1. |
| `BookingHotel:CheckInRequiresAllRoomsAssigned` | Cần chọn đủ `{RoomsCount}` phòng sạch, sẵn sàng trước khi Check-in. |
| `BookingHotel:ReassignSourceRoomNotAssigned` | Phòng nguồn cần đổi không thuộc danh sách phòng đang gán của Booking này. |
| `BookingHotel:RoomTurnoverBufferConflict` | Phòng `{RoomNumber}` không đủ khoảng đệm chuyển giao ({GapMinutes} phút < {RequiredBufferMinutes} phút) so với đơn `{ConflictingBookingCode}`. |
| `BookingHotel:TurnoverBufferOutOfRange` | Thời gian đệm chuyển giao phải nằm trong khoảng 0 đến 240 phút. |
| `BookingHotel:TurnoverBufferExceedsStandardGapConfirmationRequired` | Thời gian đệm ({TurnoverBufferMinutes} phút) vượt quá khoảng trống tiêu chuẩn ({StandardGapMinutes} phút); cần xác nhận trước khi lưu. |

---

## 3. Frontend Angular Routes & Component Contracts

- **Routes mới**:
  - `/frontdesk/room-timeline` → `RoomTimelineComponent` (`data: { portalMode: 'frontdesk' }`)
  - `/manager/room-timeline` → `RoomTimelineComponent` (`data: { portalMode: 'manager' }`)
- **Menu & Navigation**:
  - `ReceptionistLayoutComponent`: thêm mục `"Menu:FrontdeskRoomTimeline"` (icon `fa-solid fa-timeline`) ngay cạnh `Room Rack`.
  - `HotelManagerLayoutComponent`: thêm mục `"Menu:ManagerRoomTimeline"` (icon `fa-solid fa-timeline`) ngay cạnh `Bookings` / `Rooms`.
  - `RoomRackComponent` & `RoomTimelineComponent`: thêm cụm nút chuyển chế độ xem (`Lưới phòng` ↔ `Dòng thời gian`) trên thanh tiêu đề (khi ở Frontdesk).
- **Shared Modals**:
  - `FrontdeskMultiRoomAssignModalComponent`: dùng chung từ Timeline, Reservations, Check-in/out; hỗ trợ 2 chế độ: (1) chọn `0..RoomsCount` phòng cho đơn chưa Check-in, và (2) đổi 1-đổi-1 `FromRoomId -> ToRoomId` (cho cả `Confirmed` và `CheckedIn`).
  - `FrontdeskTimeConflictModalComponent`: mở từ Drawer chi tiết thanh Booking trên Timeline; nhập giờ nhận/trả thử nghiệm → gọi `check-time-conflict` → hiển thị Booking xung đột + gợi ý phòng thay thế + nút mở `FrontdeskMultiRoomAssignModalComponent` ở chế độ `reassign-room` cho Booking kế tiếp!
- **Service Angular**:
  - `FrontdeskTimelineService` (`angular/src/app/admin/services/frontdesk/frontdesk-timeline.service.ts`) + mở rộng `FrontdeskService` (`assignRooms`, `reassignRoom`, `getAvailableRooms` với `forCheckIn`, `checkIn` với `roomIds`).
