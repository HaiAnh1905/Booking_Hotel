# Hợp Đồng API, Mã Lỗi & Sự Kiện SignalR (Phase 1): RM-042

**Feature:** `042-concurrent-room-locking` | **Date:** 2026-12-23

---

## 1. Cập Nhật Endpoints Đặt Phòng Khách Hàng (`/api/app/customer-bookings`)

### 1.1. `POST /api/app/customer-bookings/prepare` (Mở rộng — Tự động cấp/tái sử dụng Soft Hold 10 phút)

**Request DTO (`PrepareCustomerBookingInput` — mở rộng tương thích ngược):**
```json
{
  "hotelId": "guid",
  "roomTypeId": "guid",
  "ratePlanId": "guid | null",
  "checkInDate": "2026-12-31",
  "checkOutDate": "2027-01-03",
  "adults": 2,
  "children": 0,
  "rooms": 1,
  "existingHoldId": "guid | null",
  "preserveExistingHoldOnFailure": false,
  "skipHoldMutation": false
}
```
- `preserveExistingHoldOnFailure = true` khi khách đổi ngày lưu trú ngay trên trang `/booking`: nếu ngày mới hết phòng, Backend giữ nguyên Hold cũ (`FR-007`).
- `skipHoldMutation = true` (`F2`) dùng cho thao tác đồng bộ khuyến mãi ngầm (`syncPromotionsSilently`): chỉ đọc trạng thái Hold hiện tại (nếu còn hạn) & danh sách ưu đãi mới nhất, tuyệt đối không cấp mới hoặc gia hạn Hold.
- `preserveExistingHoldOnFailure = false` & `skipHoldMutation = false` (mặc định) khi khách vào luồng đặt phòng mới: thực thi `Q2: A` (nhả Hold cũ nếu có, cấp Hold mới 10 phút nếu còn phòng; nếu chỉ đổi `RatePlanId` cùng hạng phòng/ngày/số phòng thì cập nhật `RatePlanId` trên Hold cũ giữ nguyên `ExpiresAtUtc`).

**Response DTO (`CustomerBookingCheckoutContextDto` — bổ sung trường mới):**
```json
{
  "isAvailable": true,
  "availableRoomCount": 1,
  "serverNowUtc": "2026-12-23T03:00:00Z",
  "activeHold": {
    "holdId": "guid",
    "hotelId": "guid",
    "roomTypeId": "guid",
    "checkInDate": "2026-12-31",
    "checkOutDate": "2027-01-03",
    "roomsCount": 1,
    "expiresAtUtc": "2026-12-23T03:10:00Z",
    "remainingSeconds": 600,
    "holdDurationMinutes": 10
  }
}
```
- `activeHold` là `null` nếu lựa chọn không còn đủ phòng (`isAvailable = false`).

---

### 1.2. `POST /api/app/customer-bookings/holds/release` (Mới — Nhả phòng chủ động)

- **Authorization:** `[Authorize]` + Customer-only + Zero IDOR (`hold.UserId == CurrentUser.GetId()`).
- **Request (`ReleaseRoomHoldInput`):**
```json
{
  "holdId": "guid",
  "reason": "CustomerLeftCheckout"
}
```
- **Response:** `204 No Content` (Idempotent: nếu Hold đã nhả/hết hạn/chuyển đổi hoặc không tồn tại thì trả `204` không lỗi).
- **Side Effects:** Chuyển `Active -> Released`, phát SignalR `RoomInventoryHoldChanged` cho `Hotel:{hotelId}`.

---

### 1.3. `POST /api/app/customer-bookings/holds/reacquire` (Mới — Giữ lại phòng sau khi hết 10 phút)

- **Authorization:** `[Authorize]` + Customer-only.
- **Request:** `PrepareCustomerBookingInput` (dùng lại lựa chọn hiện tại trên `/booking`).
- **Behavior:** Tương đương `prepare` nhưng ép tạo phiên giữ phòng mới 10 phút nếu phòng vẫn còn trống; nếu đã hết phòng trả `isAvailable = false`, `activeHold = null`.
- **Response:** `CustomerBookingCheckoutContextDto`.

---

### 1.4. `POST /api/app/customer-bookings` (Mở rộng `CreateCustomerBookingInput`)

- Bổ sung trường tùy chọn:
  ```json
  {
    "holdId": "guid | null",
    "...existingFields": "..."
  }
  ```
- **Hành vi:**
  - **Bước 0 (`F4`):** Kiểm tra `IdempotencyKey` **trước tiên** (nếu đã tạo đơn trước đó → trả ngay đơn đã tạo, tránh bấm đúp ngay sau khi Hold chuyển `Converted` bị báo lỗi hết hạn giả).
  - Nếu `holdId` có giá trị: xác thực thuộc về `CurrentUser` và đang `Active` với `ExpiresAtUtc > utcNow`; nếu đã hết hạn/nhả → ném `403 BusinessException("BookingHotel:RoomHoldExpired")`.
  - Nếu hợp lệ: đánh giá tồn kho với `excludeHoldId = hold.Id`, tạo `Booking`, chuyển `hold.MarkConverted(booking.Id, utcNow)` nguyên tử trong cùng transaction + `sp_getapplock`.
  - Nếu `holdId == null`: tự động kiểm tra nếu user đang có Hold khớp đang `Active` để chuyển đổi, hoặc kiểm tra tồn kho trực tiếp (bảo toàn 100% tương thích ngược).

---

## 2. Mã Lỗi Nghiệp Vụ & Bản Địa Hóa (VI / EN)

| Mã lỗi (`BusinessException.Code`) | Tiếng Việt (`vi.json`) | Tiếng Anh (`en.json`) |
| --- | --- | --- |
| `BookingHotel:InventoryLockTimeout` | Hệ thống đang xử lý nhiều yêu cầu cho hạng phòng này. Vui lòng thử lại sau vài giây. | High demand for this room right now. Please try again in a few seconds. |
| `BookingHotel:InventoryLockFailed` | Không thể khóa tồn kho phòng tại thời điểm này. Vui lòng thử lại. | Unable to acquire room inventory lock right now. Please try again. |
| `BookingHotel:RoomHoldExpired` | Thời gian giữ phòng tạm thời đã hết. Vui lòng giữ lại phòng hoặc chọn phòng khác. | Your room hold has expired. Please re-hold the room or select another option. |
| `BookingHotel:PhysicalRoomConcurrencyConflict` | Phòng vật lý này vừa được gán hoặc cập nhật bởi một thao tác khác. Vui lòng tải lại và chọn phòng khác. | This physical room was just assigned or updated by another operation. Please refresh and choose another room. |

---

## 3. Sự Kiện Thời Gian Thực SignalR (`RM-029` + `F1`)

- **Enum (`RealtimeEventType`):** `RoomInventoryHoldChanged = 203`
- **Module:** `RealtimeModules.Rooms` (`"Rooms"`)
- **Groups (`F1` — Cô lập PII chặt chẽ):**
  - `Hotel:{hotelId}` (nhân sự khách sạn: Frontdesk / Manager / TenantAdmin).
  - `PublicHotel:{hotelId}` (**nhóm mới không chứa PII** dành cho Khách hàng đang xem `/hotels/:id`, tham gia qua `JoinPublicHotelAvailabilityAsync(hotelId)` / rời qua `LeavePublicHotelAvailabilityAsync(hotelId)` trên `BookingHotelRealtimeHub` — chỉ nhận tín hiệu biến động tồn kho `{ hotelId, roomTypeId }`, tuyệt đối không phát dữ liệu khách/booking/folio).
- **Actions:** `"HoldAcquired"`, `"HoldUpdated"`, `"HoldReleased"`, `"HoldExpired"`
- **Metadata:** `{ "roomTypeId": "...", "roomsCount": "1" }`
- **Client Handling:**
  - `HotelDetailComponent`: tham gia nhóm `PublicHotel:{hotelId}` khi mở `/hotels/:id` (và rời nhóm trong `ngOnDestroy`), nhận `RoomInventoryHoldChanged` khớp `hotelId` để tự động làm mới số phòng trống khả dụng mà không cần F5.
  - Khi `Q2: A` nhả Hold cũ ở Khách sạn A để cấp Hold mới ở Khách sạn B (`F4`), Backend phát sự kiện cho **cả `oldHold.HotelId` lẫn `newHold.HotelId`**.
  - Các màn hình Lễ tân (`Room Rack`, `Timeline`, `Reservations`) vốn đã `bindRealtimeRefresh([RealtimeModules.Rooms, ...])` trên `Hotel:{hotelId}` nên tự động đồng bộ.
