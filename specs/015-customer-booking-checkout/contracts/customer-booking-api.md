# Hợp Đồng API: RM-014 Đặt Phòng Khách Hàng & My Bookings

**Đường dẫn gốc (Base Route)**: `/api/app/customer-bookings`  
**Phân quyền**: `[Authorize]` (Bắt buộc khách hàng đã đăng nhập trên toàn bộ endpoint; giới hạn nghiêm ngặt theo `CurrentUser.GetId()`).

---

## 1. Chuẩn Bị Dữ Liệu Checkout & Tự Động Điền Người Đặt

### `POST /api/app/customer-bookings/prepare`

Xác thực lại phòng trống theo thời gian thực, sức chứa, hạn chế CTA/CTD, giá từng đêm chuẩn xác từ Backend, quy định khách sạn và trả về thông tin người đặt điền sẵn từ tài khoản đang đăng nhập. **Không** tạo đơn đặt phòng.

**Dữ liệu gửi lên (`PrepareCustomerBookingInput`)**:

```json
{
  "hotelId": "guid",
  "roomTypeId": "guid",
  "ratePlanId": "guid | null",
  "checkInDate": "2026-12-01",
  "checkOutDate": "2026-12-03",
  "adults": 2,
  "children": 0,
  "rooms": 1
}
```

**Dữ liệu trả về (`CustomerBookingCheckoutContextDto`)**:

```json
{
  "isAvailable": true,
  "unavailableReason": 0,
  "hotelId": "guid",
  "hotelName": "Red Sun Airport Saigon Hotel",
  "hotelCode": "ASH-SG-1",
  "hotelStarRating": 3,
  "hotelAddress": "...",
  "hotelCity": "Thành phố Hồ Chí Minh",
  "hotelPhone": "...",
  "hotelEmail": "...",
  "hotelThumbnailUrl": "https://...",
  "standardCheckInTime": "14:00",
  "standardCheckOutTime": "12:00",
  "houseRules": "...",
  "roomTypeId": "guid",
  "roomTypeName": "Deluxe King",
  "sizeSquareMeters": 28,
  "maxOccupancy": 2,
  "availableRoomCount": 4,
  "checkInDate": "2026-12-01",
  "checkOutDate": "2026-12-03",
  "nights": 2,
  "adults": 2,
  "children": 0,
  "guests": 2,
  "rooms": 1,
  "quote": { "...PublicRatePlanQuoteDto..." },
  "paymentPolicy": 1,
  "expectedPaymentAmount": 900000,
  "prefillBooker": {
    "fullName": "Nguyen Van A",
    "email": "user@example.com",
    "phone": "0901234567"
  }
}
```

---

## 2. Tạo Đơn Đặt Phòng Chính Thức

### `POST /api/app/customer-bookings`

Thực thi 6 bước tạo đơn chuẩn xác dưới cơ chế khóa đồng thời chống đặt trùng phòng cuối:

1. Kiểm tra lại phòng trống thực tế (bao gồm số lượng phòng đặt & lịch đóng phòng).
2. Kiểm tra lại gói giá, điều kiện CTA/CTD và tính lại tổng tiền tại Backend (nếu `expectedTotalAmount` khác với giá mới tính lại, trả về mã lỗi thay đổi giá để khách xác nhận lại).
3. Kiểm tra tính hợp lệ của thông tin người đặt, khách lưu trú từng phòng (Phòng 1 bắt buộc khi đặt hộ; Phòng 2..N nếu để trống tự mặc định theo tên người đặt hoặc tên khách chính Phòng 1) và các cờ xác nhận điều khoản/chính sách.
4. Tạo bản ghi `Booking` + `BookingRoomGuest` với `TenantId = hotel.TenantId` và mã `BookingCode` duy nhất.
5. Ghi nhận `PaymentPolicy`, `ExpectedPaymentAmount` (với `PayDeposit`: mặc định **30% tổng tiền**, làm tròn đến 1.000 VNĐ) và `PaymentStatus = Unpaid`.
6. Gán `BookingStatus` (`PendingConfirmation` cho `PayAtHotel`, `PendingPayment` cho thanh toán trước) và gửi email xác nhận (không chặn giao dịch).

**Dữ liệu gửi lên (`CreateCustomerBookingInput`)**:

```json
{
  "idempotencyKey": "uuid-v4",
  "hotelId": "guid",
  "roomTypeId": "guid",
  "ratePlanId": "guid | null",
  "checkInDate": "2026-12-01",
  "checkOutDate": "2026-12-03",
  "adults": 2,
  "children": 0,
  "rooms": 2,
  "expectedTotalAmount": 1800000,
  "booker": {
    "fullName": "Nguyen Van A",
    "email": "user@example.com",
    "phone": "0901234567",
    "country": "Vietnam"
  },
  "isBookingForSomeoneElse": true,
  "roomGuests": [
    {
      "roomIndex": 1,
      "guestFullName": "Tran Van B",
      "guestNationality": "Vietnam",
      "guestContactInfo": "0912345678",
      "isSameAsBooker": false
    },
    {
      "roomIndex": 2,
      "guestFullName": "Le Thi C",
      "guestNationality": "Vietnam",
      "guestContactInfo": "",
      "isSameAsBooker": false
    }
  ],
  "specialRequests": {
    "extraBed": false,
    "nonSmokingRoom": true,
    "earlyCheckIn": true,
    "estimatedArrivalTime": "13:00",
    "notes": "Ưu tiên tầng yên tĩnh nếu có"
  },
  "acceptedBookingTerms": true,
  "acceptedCancellationAndPaymentPolicy": true
}
```

**Dữ liệu trả về (`CustomerBookingDetailDto`)**:
Trả về toàn bộ chi tiết đơn vừa lưu gồm `id`, `bookingCode`, thông tin khách sạn, hạng phòng & gói giá, ngày & giờ nhận/trả phòng, thông tin người đặt, `roomGuests[]`, `specialRequests`, `dailyPrices[]`, `totalAmount`, `expectedPaymentAmount`, `paymentPolicy`, `paymentStatus`, `bookingStatus`, chính sách hủy và `creationTime`.

**Mã lỗi nghiệp vụ**:

- `BookingHotel:RoomNoLongerAvailable` — Phòng cuối đã có người đặt / không đủ số phòng / phòng đang đóng.
- `BookingHotel:PriceChangedDuringCheckout` — Giá đã thay đổi trong lúc khách đang điền biểu mẫu (kèm giá mới).
- `BookingHotel:RatePlanUnavailable` — Gói giá đã ngừng mở bán hoặc bị chặn CTA/CTD.
- `BookingHotel:PolicyAcceptanceRequired` — Chưa tick đồng ý điều khoản đặt phòng hoặc chính sách hủy/thanh toán.
- `BookingHotel:RoomGuestsIncomplete` — Thiếu họ tên khách lưu trú ở một hoặc nhiều phòng.

---

## 3. Danh Sách Đơn Đặt Phòng Của Tôi (My Bookings)

### `GET /api/app/customer-bookings/my`

Trả về danh sách phân trang các đơn đặt phòng thuộc riêng tài khoản `CurrentUser.GetId()`, sắp xếp mới nhất trước (`CreationTime DESC`).

**Tham số truy vấn (`GetMyBookingsInput`)**:

- `bookingStatus?: BookingStatus` (lọc theo trạng thái, tùy chọn)
- `skipCount?: number` (mặc định 0)
- `maxResultCount?: number` (mặc định 10, tối đa 50)

**Dữ liệu trả về**: `PagedResultDto<CustomerBookingSummaryDto>`

---

## 4. Xem Chi Tiết Đơn Đặt Phòng / Trang Xác Nhận

### `GET /api/app/customer-bookings/{id}`

Trả về `CustomerBookingDetailDto` cho đơn thuộc quyền sở hữu của `CurrentUser.GetId()`. Trả về `404 NotFound` / `403 Forbidden` nếu đơn không thuộc khách hàng đang đăng nhập.

---

## 5. Định Tuyến Frontend Angular (Customer Portal)

| Đường dẫn (Route)           | Guard               | Component                      | Mục đích                                             |
| --------------------------- | ------------------- | ------------------------------ | ---------------------------------------------------- |
| `/booking`                  | `customerAuthGuard` | `BookingCheckoutComponent`     | Bước 5 & 6: Thông tin đặt phòng + Kiểm tra thông tin |
| `/booking/confirmation/:id` | `customerAuthGuard` | `BookingConfirmationComponent` | Bước 8: Màn hình Xác nhận đặt phòng                  |
| `/my-bookings`              | `customerAuthGuard` | `MyBookingsComponent`          | Bước 9: Danh sách My Bookings & xem chi tiết chỉ đọc |
