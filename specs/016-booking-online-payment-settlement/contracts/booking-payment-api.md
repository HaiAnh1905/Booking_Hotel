# Hợp Đồng API: Thanh Toán Đặt Phòng & Xác Nhận Thu Tiền (RM-015)

**Tính năng**: `016-booking-online-payment-settlement`  
**Base URLs**:
- Khách hàng & Cổng thanh toán: `/api/app/booking-payments`
- Quầy Lễ tân: `/api/app/frontdesk/reservations`

---

## 1. API Thanh Toán Trực Tuyến (`BookingPaymentController`)

### 1.1 Khởi tạo phiên thanh toán trực tuyến
- **Endpoint**: `POST /api/app/booking-payments/initiate`
- **Phân quyền**: `[Authorize]` (Khách hàng đã đăng nhập, phải là chủ đơn đặt phòng)
- **Request Body**:
```json
{
  "bookingId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "bankCode": null
}
```
- **Response (`200 OK`)**:
```json
{
  "transactionId": "...",
  "transactionCode": "PAY-20261126-A1B2C3",
  "bookingId": "...",
  "bookingCode": "BH-20261126-F8FB2D",
  "amount": 450000,
  "currency": "VND",
  "providerMode": "Simulated",
  "paymentUrl": "http://localhost:4200/booking/payment/simulated?txnCode=PAY-20261126-A1B2C3&amount=450000&bookingCode=BH-20261126-F8FB2D&sig=..."
}
```
- **Lỗi nghiệp vụ**:
  - `BookingHotel:CustomerBookingNotFound` — Đơn không tồn tại hoặc không thuộc người dùng hiện tại.
  - `BookingHotel:BookingAlreadyPaid` — Đơn đã thanh toán.
  - `BookingHotel:BookingNotEligibleForOnlinePayment` — Đơn không ở trạng thái `PendingPayment`.

---

### 1.2 Hoàn tất giao dịch trên Cổng Mô Phỏng (chỉ dùng khi `providerMode == "Simulated"`)
- **Endpoint**: `POST /api/app/booking-payments/simulated-complete`
- **Phân quyền**: `[Authorize]` (Khách hàng chủ đơn)
- **Request Body**:
```json
{
  "transactionCode": "PAY-20261126-A1B2C3",
  "signature": "<hmac-sha512-from-initiate>",
  "outcome": "Success",
  "bankCode": "VNPAYQR"
}
```
*(Giá trị `outcome`: `"Success"` → mã `00`, `"Failed"` → mã `99`, `"Cancelled"` → mã `24`)*
- **Response (`200 OK`)**: Trả về `ReturnUrl` đã được Backend ký `HMAC-SHA512` (để Frontend điều hướng sang `/booking/payment/return?...` đi qua đúng luồng xác thực chuẩn):
```json
{
  "returnUrl": "/booking/payment/return?vnp_TxnRef=PAY-20261126-A1B2C3&vnp_Amount=45000000&vnp_ResponseCode=00&vnp_TransactionStatus=00&vnp_TransactionNo=SIM20261126143000&vnp_BankCode=VNPAYQR&vnp_SecureHash=..."
}
```

---

### 1.3 Xác thực kết quả Return URL từ cổng thanh toán
- **Endpoint**: `POST /api/app/booking-payments/verify-return`
- **Phân quyền**: `[AllowAnonymous]` (bảo vệ bằng xác thực chữ ký `HMAC-SHA512` bắt buộc)
- **Request Body**:
```json
{
  "queryParameters": {
    "vnp_TxnRef": "PAY-20261126-A1B2C3",
    "vnp_Amount": "45000000",
    "vnp_ResponseCode": "00",
    "vnp_TransactionStatus": "00",
    "vnp_TransactionNo": "SIM20261126143000",
    "vnp_BankCode": "VNPAYQR",
    "vnp_SecureHash": "..."
  }
}
```
- **Response (`200 OK`)**:
```json
{
  "isSuccess": true,
  "isSignatureValid": true,
  "transactionCode": "PAY-20261126-A1B2C3",
  "bookingId": "...",
  "bookingCode": "BH-20261126-F8FB2D",
  "amount": 450000,
  "currency": "VND",
  "transactionStatus": 2,
  "bookingStatus": 2,
  "paymentStatus": 3,
  "responseCode": "00",
  "gatewayTransactionNo": "SIM20261126143000",
  "bankCode": "VNPAYQR",
  "paidAt": "2026-11-26T07:35:00Z",
  "messageKey": "Payment:ResultSuccessMessage"
}
```

---

### 1.4 Webhook IPN cho VNPay Sandbox / Production
- **Endpoint**: `GET /api/app/booking-payments/vnpay-ipn`
- **Phân quyền**: `[AllowAnonymous]` (xác thực `vnp_SecureHash` bằng `VnPay:HashSecret`)
- **Response (`200 OK`)** theo chuẩn đặc tả VNPay:
```json
{ "RspCode": "00", "Message": "Confirm Success" }
```
*(Các mã chuẩn VNPay: `00` thành công, `01` không tìm thấy giao dịch, `02` đơn đã cập nhật trước đó, `04` sai số tiền, `97` sai chữ ký)*

---

### 1.5 Tra cứu lịch sử giao dịch theo Booking (Khách hàng)
- **Endpoint**: `GET /api/app/booking-payments/by-booking/{bookingId}`
- **Phân quyền**: `[Authorize]` (chỉ chủ đơn)
- **Response (`200 OK`)**: Danh sách `BookingPaymentTransactionDto[]` sắp xếp mới nhất trước.

---

## 2. API Mở Rộng Quầy Lễ Tân (`FrontdeskReservationController`)

### 2.1 Xác nhận đã thu tiền tại quầy
- **Endpoint**: `POST /api/app/frontdesk/reservations/{id}/mark-paid`
- **Phân quyền**: `[Authorize(BookingHotelPermissions.Bookings.Default)]` + `CheckFrontdeskHotelAccessAsync(input.HotelId)`
- **Request Body**:
```json
{
  "hotelId": "...",
  "method": 3,
  "referenceCode": "VCB-998877",
  "notes": "Khách chuyển khoản tại quầy lễ tân"
}
```
*(Giá trị `method`: `3 = Cash`, `4 = BankTransfer`, `5 = CardPos`)*
- **Response (`200 OK`)**: `FrontdeskReservationDetailDto` đã cập nhật `paymentStatus = 3 (Paid)`, `bookingStatus = 2 (Confirmed)` (nếu trước đó là `PendingPayment`), kèm danh sách `paymentTransactions` mới nhất.

### 2.2 Hủy đơn `PendingPayment` (Mở rộng API có sẵn)
- **Endpoint**: `POST /api/app/frontdesk/reservations/{id}/cancel`
- **Thay đổi hành vi**: Cho phép hủy đơn ở trạng thái `PendingPayment (8)` (bắt buộc `reason` >= 5 ký tự) và tự động đánh dấu mọi `PaymentTransaction` đang `Pending` của đơn đó sang `Cancelled (4)`.
