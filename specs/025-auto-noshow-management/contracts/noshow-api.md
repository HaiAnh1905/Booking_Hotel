# API Contracts: RM-025 — Auto No-Show, Late Arrival Hold & Controlled Reinstate

## 1. Hotel Profile — No-Show Policy Configuration
**Endpoint**: `GET /api/app/manager/hotel-profile/{id}` & `PUT /api/app/manager/hotel-profile/{id}`  
**Authorization**: `BookingHotelPermissions.Hotels.Default` + `CheckHotelManagerAccessAsync(id)`

Thêm 3 trường vào `HotelProfileDto` và `UpdateHotelProfileDto`:
```json
{
  "autoNoShowEnabled": true,
  "noShowCutoffTime": "23:59",
  "noShowCutoffNextDay": false
}
```

---

## 2. Frontdesk Reservations — No-Show & Late Arrival Endpoints
Base route: `/api/app/frontdesk/reservations`

### 2.1 Preview No-Show
- **Method & URL**: `GET /api/app/frontdesk/reservations/{id}/noshow-preview?hotelId={hotelId}`
- **Authorization**: `BookingHotelPermissions.Bookings.MarkNoShow`
- **Response (`FrontdeskNoShowPreviewDto`)**:
  - `bookingId`, `bookingCode`, `bookingStatus`
  - `canMarkNoShow` (`bool`), `blockReason` (`string?`)
  - `isBeforeCutoff` (`bool`) — `true` nếu đã qua `StandardCheckInTime` nhưng chưa qua `NoShowCutoffTime`
  - `effectiveCutoffLocal` (`DateTime`)
  - `isLateArrivalGuaranteed` (`bool`), `lateArrivalHoldUntil` (`DateTime?`)
  - `ratePlanName` (`string`), `isRefundable` (`bool`)
  - `totalAmount`, `totalPaidAmount`, `estimatedPenaltyAmount`, `estimatedRefundDueAmount` (`decimal`)
  - `assignedRoomNumbersToRelease` (`string[]`)

### 2.2 Confirm Manual No-Show (Receptionist / Manager)
- **Method & URL**: `POST /api/app/frontdesk/reservations/{id}/mark-noshow`
- **Authorization**: `BookingHotelPermissions.Bookings.MarkNoShow`
- **Request (`FrontdeskMarkNoShowInput`)**:
  - `hotelId` (`Guid`, required)
  - `reason` (`string`, required, min 5, max 500)
- **Response (`NoShowExecutionResultDto`)**:
  - `bookingId`, `bookingCode`, `bookingStatus` (`NoShow`)
  - `penaltyAmountApplied`, `refundDueAmount`
  - `releasedRoomNumbers` (`string[]`)
  - `processedAt` (`DateTime`)

### 2.3 Record / Clear Late Arrival Hold
- **Method & URL**: `POST /api/app/frontdesk/reservations/{id}/late-arrival-hold`
- **Authorization**: `BookingHotelPermissions.Bookings.Default`
- **Request (`SetLateArrivalHoldInput`)**:
  - `hotelId` (`Guid`, required)
  - `isLateArrivalGuaranteed` (`bool`)
  - `holdUntil` (`DateTime?`, required when `isLateArrivalGuaranteed == true`, must be `> hotelNow` and `<= CheckOutDate`)
  - `notes` (`string?`, max 500)
- **Response**: `FrontdeskReservationDetailDto`

### 2.4 Preview Reinstate No-Show (Next-Day Arrival Check)
- **Method & URL**: `GET /api/app/frontdesk/reservations/{id}/reinstate-preview?hotelId={hotelId}`
- **Authorization**: `BookingHotelPermissions.Bookings.Default`
- **Response (`ReinstateNoShowPreviewDto`)**:
  - `bookingId`, `bookingCode`, `roomTypeName`, `roomsCount`
  - `originalCheckInDate`, `originalCheckOutDate`
  - `remainingFromDate`, `remainingToDate`
  - `isAvailable` (`bool`), `availableRoomCount` (`int`)
  - `canReinstateDirectly` (`bool`) — `true` nếu có quyền `Bookings.ApproveException`
  - `hasPendingApprovalTicket` (`bool`)
  - `unavailableReason` (`string?`) — VD: quá ngày trả phòng hoặc hết phòng trống

### 2.5 Reinstate No-Show (Direct or Submit Approval Ticket)
- **Method & URL**: `POST /api/app/frontdesk/reservations/{id}/reinstate-noshow`
- **Authorization**: `BookingHotelPermissions.Bookings.Default`
- **Request (`ReinstateNoShowInput`)**:
  - `hotelId` (`Guid`, required)
  - `reason` (`string`, required, min 5, max 500)
- **Response (`ReinstateNoShowResultDto`)**:
  - `requiresApproval` (`bool`)
  - `approvalTicketId` (`Guid?`)
  - `reinstated` (`bool`)
  - `bookingStatus` (`BookingStatus`)

---

## 3. Business Error Codes
- `BookingHotel:CannotCheckInNoShowBooking` — Chặn Check-in trực tiếp trên đơn đã xác nhận No-Show.
- `BookingHotel:CanOnlyMarkNoShowForConfirmedBooking` — Chỉ đánh dấu No-Show cho đơn `Confirmed` chưa Check-in.
- `BookingHotel:CannotMarkNoShowBeforeCheckInTime` — Chưa đến giờ nhận phòng tiêu chuẩn của ngày nhận phòng.
- `BookingHotel:NoShowReasonRequired` — Bắt buộc nhập lý do xác nhận No-Show (tối thiểu 5 ký tự).
- `BookingHotel:CannotReinstateNonNoShowBooking` — Chỉ khôi phục được đơn đang ở trạng thái `NoShow`.
- `BookingHotel:CannotReinstateAfterCheckOutDate` — Kỳ lưu trú gốc đã kết thúc (`today >= CheckOutDate`).
- `BookingHotel:NoInventoryAvailableForReinstate` — Hết phòng trống cho quãng lưu trú còn lại; cần tạo đơn mới / đổi hạng phòng.
- `BookingHotel:InvalidLateArrivalHoldTime` — Mốc giữ phòng báo đến muộn không hợp lệ.
