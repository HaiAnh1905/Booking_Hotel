# Hướng Dẫn Cấu Hình & Kiểm Thử Nhanh: Thanh Toán Đặt Phòng (RM-015)

**Tính năng**: `016-booking-online-payment-settlement`

---

## 1. Cấu Hình Cổng Thanh Toán

### Chế độ mặc định (Test ngay không cần tài khoản VNPay)
Không cần cấu hình thêm gì! Khi `VnPay:TmnCode` và `VnPay:HashSecret` trong `appsettings.json` để rỗng, hệ thống tự động sử dụng **Cổng thanh toán mô phỏng nội bộ** (có ký HMAC-SHA512 phía Backend).

### Chế độ VNPay Sandbox thực (Tùy chọn)
Thêm khối sau vào tệp `BookingHotel/src/BookingHotel.HttpApi.Host/appsettings.secrets.json` (tệp này đã có trong `.gitignore`):

```json
{
  "VnPay": {
    "TmnCode": "<MA_TERMINAL_SANDBOX_CUA_BAN>",
    "HashSecret": "<HASH_SECRET_SANDBOX_CUA_BAN>",
    "PaymentUrl": "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html",
    "ReturnUrl": "http://localhost:4200/booking/payment/return"
  }
}
```

---

## 2. Kịch Bản Kiểm Thử Đầu-Cuối (E2E)

### Kịch bản A — Khách hàng thanh toán trực tuyến thành công
1. Đăng nhập tài khoản **Customer**, chọn khách sạn & gói giá **Thanh toán trước (`PrepayBeforeCheckIn`)**, hoàn tất đặt phòng → chuyển sang `/booking/confirmation/:id` với trạng thái **Chờ thanh toán**.
2. Bấm nút **Thanh toán ngay** → chuyển sang màn hình Cổng thanh toán (`/booking/payment/simulated` hoặc VNPay Sandbox).
3. Chọn phương thức và bấm **Thanh toán thành công** → chuyển về `/booking/payment/return`.
4. Xác minh:
   - Hiển thị thông báo thanh toán thành công, mã giao dịch `PAY-...`, số tiền khớp đơn.
   - Quay lại `/booking/confirmation/:id` và `/my-bookings`: đơn hiển thị **Đã xác nhận** + **Đã thanh toán**.
   - Đăng nhập **Receptionist** (`/frontdesk/reservations`): đơn hiển thị **Đã xác nhận** + **Đã thanh toán**, mở Drawer thấy ngay nút **Gán phòng** & **Check-in** cùng lịch sử giao dịch.

### Kịch bản B — Lễ tân nhận diện `Chờ thanh toán` & Xác nhận đã thu tiền
1. Tạo 1 đơn mới ở trạng thái `Chờ thanh toán` (`PendingPayment`) nhưng **chưa** bấm thanh toán online.
2. Đăng nhập **Receptionist** → vào `/frontdesk/reservations`.
3. Xác minh:
   - Đơn hiển thị badge **Chờ thanh toán** rõ ràng (không bị trống).
   - Bộ lọc trạng thái có mục **Chờ thanh toán** và lọc đúng.
   - Mở Drawer chi tiết → thấy 2 nút **Xác nhận đã thu tiền** và **Hủy đơn**.
4. Bấm **Xác nhận đã thu tiền** → chọn *Chuyển khoản ngân hàng*, nhập mã tham chiếu → bấm **Lưu**.
5. Xác minh đơn tự động chuyển thành **Đã thanh toán** + **Đã xác nhận**, các nút **Gán phòng** và **Check-in** xuất hiện ngay lập tức.

### Kịch bản C — Lễ tân hủy đơn `Chờ thanh toán`
1. Mở Drawer 1 đơn `Chờ thanh toán` khác → bấm **Hủy đơn**.
2. Thử để trống lý do → hệ thống báo lỗi yêu cầu nhập lý do.
3. Nhập lý do hợp lệ (≥ 5 ký tự) → xác nhận → đơn chuyển sang **Đã hủy**.
4. Quay lại tài khoản Customer thử bấm thanh toán cho đơn đó → hệ thống từ chối do đơn đã hủy.
