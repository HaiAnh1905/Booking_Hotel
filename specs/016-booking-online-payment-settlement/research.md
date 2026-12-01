# Nghiên Cứu & Quyết Định Kỹ Thuật: Thanh Toán Đặt Phòng Trực Tuyến (RM-015)

**Tính năng**: `016-booking-online-payment-settlement`  
**Ngày**: 2026-11-26

---

## 1. Chiến Lược Tích Hợp VNPay Sandbox + Cổng Mô Phỏng Nội Bộ

### Quyết định
Xây dựng cơ chế **Dual-Mode Online Gateway** trong `BookingPaymentAppService` dựa trên cấu hình `VnPayOptions`:
- **Chế độ VNPay Sandbox thực (`IsVnPayConfigured == true`)**: Khi cả `VnPay:TmnCode` và `VnPay:HashSecret` đều có giá trị hợp lệ (đặt trong `appsettings.secrets.json`), `InitiateOnlinePaymentAsync` tạo URL chuyển hướng tới `https://sandbox.vnpayment.vn/paymentv2/vpcpay.html` theo đúng chuẩn VNPay API v2.1.0 (`vnp_Version=2.1.0`, `vnp_Command=pay`, `vnp_Amount = amount * 100`, `vnp_TxnRef = TransactionCode`, ký `HMAC-SHA512` sắp xếp theo thứ tự alphabet `Ordinal`).
- **Chế độ Cổng Mô Phỏng Nội Bộ (`IsVnPayConfigured == false`)**: Khi chưa điền `TmnCode` / `HashSecret`, `InitiateOnlinePaymentAsync` vẫn tạo bản ghi `PaymentTransaction` (`Pending`) trong SQL Server và trả về URL `/booking/payment/simulated?txnCode=...&sig=...` (có chữ ký HMAC-SHA512 bằng `SimulatedSecret` nội bộ). Người dùng chọn phương thức (ATM nội địa / Visa-Mastercard / QR Pay) và bấm **Thanh toán thành công (00)**, **Thất bại (99)** hoặc **Hủy (24)** → gọi Backend ký kết quả và chuyển về `/booking/payment/return` đi qua **đúng cùng luồng xác thực chữ ký & cập nhật trạng thái** như VNPay thật.

### Lý do
- Không phụ thuộc bên thứ 3 để kiểm thử 100% luồng E2E ngay lập tức trên máy local.
- Khi có tài khoản VNPay Sandbox, chỉ cần điền `TmnCode` + `HashSecret` vào `appsettings.secrets.json` là chạy VNPay thực mà không cần sửa một dòng code nào.

---

## 2. Xử Lý Đa Khách Thuê (Multi-Tenancy) Cho Thanh Toán Khách Hàng & IPN

### Quyết định
- Mọi thao tác đọc/ghi `Booking` và `PaymentTransaction` trong `BookingPaymentAppService` (dành cho Customer ở ngữ cảnh Host `CurrentTenant.Id == null` hoặc IPN `[AllowAnonymous]`) đều bọc trong `using (_dataFilter.Disable<IMultiTenant>())`, và gán đúng `TenantId = booking.TenantId` khi tạo `PaymentTransaction` mới.
- **Bảo vệ quyền truy cập**:
  - `InitiateOnlinePaymentAsync`, `GetByBookingAsync`, `CompleteSimulatedPaymentAsync`: yêu cầu `[Authorize]` và đối chiếu chủ sở hữu đơn (`booking.GuestId == CurrentUser.Id` hoặc so khớp `booking.GuestEmail` với `CurrentUser.Email` không phân biệt hoa thường).
  - `VerifyReturnAsync` và `HandleVnPayIpnAsync`: xác thực bắt buộc bằng chữ ký `HMAC-SHA512` + đối chiếu `TransactionCode` và `Amount` từ DB; không phụ thuộc vào quyền người gọi để hỗ trợ trường hợp IPN từ máy chủ VNPay gọi về không có JWT.

### Lý do
- Đồng nhất hoàn toàn với kiến trúc `CustomerBookingAppService` đã kiểm chứng thành công ở `RM-014`.
- Đảm bảo dữ liệu `PaymentTransaction` thuộc đúng `TenantId` của khách sạn để Lễ tân (`CurrentTenant.Id == hotel.TenantId`) đọc được trực tiếp mà không cần tắt bộ lọc tenant.

---

## 3. Chống Trùng Lặp (Idempotency) & Tranh Chấp Đồng Thời (Race Condition)

### Quyết định
- **Idempotency theo `TransactionCode`**:
  - Mỗi `PaymentTransaction` có mã duy nhất `PAY-yyyyMMdd-XXXXXX` (unique index trong DB).
  - Nếu `VerifyReturnAsync` và `HandleVnPayIpnAsync` cùng đến cho một giao dịch đã `Succeeded`, hệ thống kiểm tra `tx.Status == PaymentTransactionStatus.Succeeded` và trả về kết quả thành công ngay mà không cập nhật lặp.
- **Chống thanh toán 2 lần cho cùng một `Booking`**:
  - Nếu `booking.PaymentStatus == PaymentStatus.Paid`, cả `InitiateOnlinePaymentAsync` và `MarkPaidAsync` đều từ chối với lỗi nghiệp vụ `BookingHotel:BookingAlreadyPaid`.
  - Khi một giao dịch thành công (online hoặc thu tại quầy), mọi giao dịch `Pending` khác của cùng `BookingId` được tự động chuyển sang `Cancelled` để tránh bị hoàn tất chồng chéo.
  - Sử dụng khóa theo `BookingId` trong tiến trình (`SemaphoreSlim` tương tự `CustomerBookingAppService`) kết hợp `ConcurrencyStamp` của ABP AggregateRoot để ngăn race condition giữa Callback và Lễ tân bấm **Xác nhận đã thu tiền**.

---

## 4. Quy Tắc Cập Nhật Trạng Thái `Booking` Khi Thanh Toán Thành Công

### Quyết định
- **Tính `PaymentStatus`**:
  - Nếu `booking.PaymentPolicy == BookingPaymentPolicy.PayDeposit` và `paidAmount < booking.TotalAmount` → `PaymentStatus = PaymentStatus.PartiallyPaid`, `DepositAmount = paidAmount`.
  - Ngược lại (`PayOnline`, `PayFullAmount`, `PayAtHotel`, hoặc tổng số tiền đã thu `>= TotalAmount`) → `PaymentStatus = PaymentStatus.Paid`, `DepositAmount = booking.TotalAmount` (hoặc giữ mức thực thu tương ứng).
- **Chuyển `BookingStatus`**:
  - Nếu `booking.BookingStatus == BookingStatus.PendingPayment` → tự động chuyển sang `BookingStatus.Confirmed` để Lễ tân thấy ngay nút **Gán phòng** & **Check-in**.
  - Nếu Lễ tân bấm **Xác nhận đã thu tiền** cho đơn đang ở `PendingConfirmation`, `Confirmed`, hoặc `CheckedIn` (đơn `PayAtHotel`) → cập nhật `PaymentStatus = PaymentStatus.Paid` và **giữ nguyên `BookingStatus`** hiện tại.
- **Hủy đơn `PendingPayment`**:
  - Cho phép `FrontdeskStayDomainService.ValidateCanCancel` chấp nhận `PendingPayment`, `PendingConfirmation`, `Confirmed`.
  - Khi hủy thành công, chuyển `BookingStatus = Cancelled`, lưu `CancellationReason`, và đánh dấu tất cả `PaymentTransaction` đang `Pending` của đơn đó thành `Cancelled`.
